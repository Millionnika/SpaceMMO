using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class SectorWindow
    {
        private const string Pref = "SpaceMMO.SectorEditor.";
        private readonly HashSet<int> selection = new(), hidden = new(), locked = new();
        private readonly HashSet<string> folded = new();
        private int tab, anchor = -1, hover = -1, labels, sort;
        private string filter = "", category = "";
        private bool isolate, radii, focusNext, moved;
        private Vector2 treeScroll, boxStart, boxEnd;
        private Rect Box => Rect.MinMaxRect(Mathf.Min(boxStart.x,boxEnd.x), Mathf.Min(boxStart.y,boxEnd.y),
            Mathf.Max(boxStart.x,boxEnd.x), Mathf.Max(boxStart.y,boxEnd.y));

        private void ResetTree()
        {
            hidden.Clear();
            locked.Clear();
            selection.Clear();
            selected = anchor = -1;
            isolate = focusNext = false;
            drag = tab = 0;
            filter = category = "";
        }

        private void UndoTree()
        {
            ResetTree();
            EndPlacement();
            Refresh();
        }

        private bool Visible(int i) => !hidden.Contains(i) && (!isolate || selection.Contains(i));
        private bool Editable => selection.Count > 0 && !selection.Overlaps(locked);

        private void Sync(int last)
        {
            selected = selection.Contains(last) ? last : selection.Count == 0 ? -1 : selection.Min();
            if (selected < 0) isolate = false;
            if (selection.Count != 1 && tab == 2) tab = 1;
            Repaint();
        }

        private void SelectPoint(int i, bool toggle = false)
        {
            if (!toggle) selection.Clear();
            if (i >= 0 && !selection.Add(i)) selection.Remove(i);
            anchor = i;
            Sync(i);
        }

        private void DeleteSelection()
        {
            if (!Editable || !EditorUtility.DisplayDialog("Удаление объектов", $"Удалить из сектора объектов: {selection.Count}?", "Удалить", "Отмена")) return;
            Undo.RecordObject(draft, "Удалить объекты");
            foreach (int i in selection.OrderByDescending(x => x)) draft.points.RemoveAt(i);
            Remap(hidden);
            Remap(locked);
            SelectPoint(-1);
            hasUnsavedChanges = true;
            void Remap(HashSet<int> set)
            {
                var ids = set.Select(i => i - selection.Count(x => x < i)).ToArray();
                set.Clear();
                set.UnionWith(ids);
            }
        }

        private void Duplicate()
        {
            if (!Editable) return;
            Undo.RecordObject(draft, "Дублировать объекты");
            var originals = selection.OrderBy(i => i).ToArray();
            selection.Clear();
            foreach (int i in originals)
            {
                var copy = JsonUtility.FromJson<SectorPoint>(JsonUtility.ToJson(draft.points[i]));
                copy.gateId = copy.IsGate ? System.Guid.NewGuid().ToString("N") : "";
                selection.Add(draft.points.Count);
                draft.points.Add(copy);
            }
            Sync(anchor = draft.points.Count - 1);
            MoveGroup(Vector2.one * Mathf.Max(1,step));
            hasUnsavedChanges = true;
        }

        private void MoveGroup(Vector2 delta)
        {
            foreach (int i in selection)
            {
                var p = draft.points[i];
                float radius = Mathf.Max(p.IsSafe ? p.radius : 0, p.definition && !p.definition.backdrop ? p.definition.radius : 0);
                var edge = draft.size * .5f - Vector2.one * radius;
                delta = Vector2.Max(Vector2.Min(Vector2.zero,-edge-p.position),
                    Vector2.Min(Vector2.Max(Vector2.zero,edge-p.position),delta));
            }
            foreach (int i in selection) draft.points[i].position += delta;
        }

        private void Keys(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape)
            {
                GUI.FocusControl(null);
                EndPlacement();
                SelectPoint(-1);
                drag = 0;
            }
            else if (picking || EditorGUIUtility.editingTextField || drag != 0) return;
            else if (e.keyCode == KeyCode.Delete) DeleteSelection();
            else if (EditorGUI.actionKey && e.keyCode == KeyCode.D) Duplicate();
            else if (e.keyCode == KeyCode.F && selected >= 0) focusNext = true;
            else return;
            e.Use();
        }

        private static string Group(SectorPoint p)
        {
            if (p.kind != SectorKind.Object) return Names[(int)p.kind];
            if (!p.definition) return p.category ?? "Объект";
            // Старые карточки метеоритов используют общий тип астероидов.
            if (p.definition.type == SpaceObjectType.Asteroid &&
                p.definition.displayName?.StartsWith("Метеорит",System.StringComparison.OrdinalIgnoreCase)==true)
                return "Метеорит";
            if (p.definition.type == SpaceObjectType.Custom && !string.IsNullOrEmpty(p.definition.customType))
                return p.definition.customType;
            return SpaceObjectWindow.Types[(int)p.definition.type];
        }

        private void Panel()
        {
            int next = GUILayout.Toolbar(picking ? -1 : tab, new[]{"Сектор","Объекты","Свойства"},GUILayout.Height(25));
            if (next >= 0 && (picking || next != tab))
            {
                EndPlacement();
                tab = next;
                GUI.FocusControl(null);
                if (tab == 0) SelectPoint(-1);
                GUIUtility.ExitGUI();
            }
            if (picking) { ObjectPicker(); return; }
            if (tab == 1) { Tree(); return; }
            if (tab == 2 && selection.Count != 1)
            {
                EditorGUILayout.HelpBox("Выберите один объект на карте или в списке.",MessageType.Info);
                return;
            }
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
            bool frozen = locked.Contains(selected);
            if (frozen) GUILayout.Label("Объект заблокирован в списке");
            using (new EditorGUI.DisabledScope(frozen)) Inspector();
            EditorGUILayout.EndScrollView();
        }

        private void Tree()
        {
            filter = EditorGUILayout.TextField(filter,EditorStyles.toolbarSearchField);
            var ids = Enumerable.Range(0,draft.points.Count);
            var groups = ids.GroupBy(i=>Group(draft.points[i])).OrderBy(g=>g.Key).ToArray();
            var names = new[]{"Все типы"}.Concat(groups.Select(g=>g.Key)).ToArray();
            using (new EditorGUILayout.HorizontalScope())
            {
                int choice = EditorGUILayout.Popup(Mathf.Max(0,System.Array.IndexOf(names,category)),names);
                category = choice == 0 ? "" : names[choice];
                int order = EditorGUILayout.Popup(sort,new[]{"По имени","По установке"},GUILayout.Width(105));
                if (order != sort) EditorPrefs.SetInt(Pref+"Sort",sort=order);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Показать все")) { hidden.Clear(); isolate=false; }
                using (new EditorGUI.DisabledScope(selected < 0))
                    isolate = GUILayout.Toggle(isolate,"Только выбор","Button");
            }
            treeScroll = EditorGUILayout.BeginScrollView(treeScroll);

            foreach (var group in groups)
            {
                if (category.Length>0 && category!=group.Key) continue;
                var matches = group.Where(i=>draft.points[i].Title.IndexOf(filter,System.StringComparison.OrdinalIgnoreCase)>=0);
                if (sort==0) matches=matches.OrderBy(i=>draft.points[i].Title);
                var items=matches.ToArray();
                if (items.Length==0) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    Visibility(items);
                    bool open = !folded.Contains(group.Key);
                    if (GUILayout.Button((open?"▼ ":"▶ ")+group.Key+"  ("+items.Length+")",EditorStyles.boldLabel))
                    {
                        if (open) folded.Add(group.Key); else folded.Remove(group.Key);
                        GUIUtility.ExitGUI();
                    }
                }
                if (folded.Contains(group.Key) && filter.Length==0) continue;
                foreach (int i in items)
                {

                    using var line = new EditorGUILayout.HorizontalScope();
                    bool off=hidden.Contains(i);
                    if (Eye(off))
                    {
                        if (off) hidden.Remove(i);
                        else { hidden.Add(i); selection.Remove(i); Sync(selected); }
                    }
                    var p = draft.points[i];
                    var rect = GUILayoutUtility.GetRect(GUIContent.none,EditorStyles.miniButton,GUILayout.ExpandWidth(true),GUILayout.Height(21));
                    var e = Event.current;
                    if (e.type==EventType.MouseDown && e.button==0 && rect.Contains(e.mousePosition))
                    {
                        GUI.FocusControl(null);
                        if (!hidden.Contains(i))
                        {
                            if (e.shift && anchor>=0)
                            {
                                var all = groups.Where(g=>category.Length==0 || g.Key==category)
                                    .Where(g=>filter.Length>0 || !folded.Contains(g.Key))
                                    .SelectMany(g=>sort==0 ? g.OrderBy(x=>draft.points[x].Title).AsEnumerable() : g.AsEnumerable())
                                    .Where(x=>!hidden.Contains(x) && draft.points[x].Title.IndexOf(filter,System.StringComparison.OrdinalIgnoreCase)>=0).ToList();
                                int a=all.IndexOf(anchor), b=all.IndexOf(i);
                                if (a<0) SelectPoint(i);
                                else
                                {
                                    if (!EditorGUI.actionKey) selection.Clear();
                                    selection.UnionWith(all.GetRange(Mathf.Min(a,b),Mathf.Abs(a-b)+1));
                                    Sync(i);
                                }
                            }
                            else SelectPoint(i,EditorGUI.actionKey);
                            if (e.clickCount==2) focusNext=true;
                        }
                        e.Use();
                    }
                    if (e.type==EventType.Repaint)
                        EditorStyles.miniButton.Draw(rect,new GUIContent(p.Title,p.position.ToString()),rect.Contains(e.mousePosition),false,selection.Contains(i),false);
                    bool l=locked.Contains(i);
                    if (GUILayout.Button(new GUIContent(EditorGUIUtility.IconContent(l?"LockIcon-On":"LockIcon").image,
                        l?"Разблокировать":"Защитить от изменений"),GUILayout.Width(24)))
                    {
                        if (l) locked.Remove(i); else locked.Add(i);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            GUILayout.Label($"Выбрано {selection.Count} из {draft.points.Count}   ·   Скрыто {hidden.Count}");
            using (new EditorGUI.DisabledScope(!Editable))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Дублировать")) Duplicate();
                if (GUILayout.Button("Удалить")) DeleteSelection();
            }
        }

        private static bool Eye(bool off) => GUILayout.Button(
            new GUIContent(EditorGUIUtility.IconContent(off?"scenevis_hidden_hover":"scenevis_visible_hover").image,
                off?"Показать на карте":"Скрыть на карте"),GUILayout.Width(24));

        private void Visibility(int[] items)
        {
            bool off = items.All(hidden.Contains);
            if (!Eye(off)) return;
            if (off) hidden.ExceptWith(items);
            else { hidden.UnionWith(items); selection.ExceptWith(items); Sync(selected); }
        }
    }
}
