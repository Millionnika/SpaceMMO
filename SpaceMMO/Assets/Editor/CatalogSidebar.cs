using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed class CatalogSidebar<T> where T : ScriptableObject
    {
        private string query = "";
        private Vector2 scroll;

        public void Draw(IReadOnlyList<T> entries, T selected, Func<T, string> name, Func<T, string> id,
            Action<T> select, Action refresh, out bool create, string createLabel = "Создать")
        {
            using var column = new EditorGUILayout.VerticalScope(GUILayout.Width(215));
            create = GUILayout.Button(createLabel);
            EditorGUILayout.LabelField("Поиск по названию или ID", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                string next = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
                if (next != query)
                {
                    query = next;
                    scroll = Vector2.zero;
                }
                if (GUILayout.Button("Обновить", GUILayout.Width(75)))
                {
                    refresh();
                    return;
                }
            }

            string filter = query.Trim();
            using var list = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = list.scrollPosition;
            int matches = 0;
            foreach (var entry in entries)
            {
                if (entry == null) continue;
                string title = name(entry);
                string identifier = id(entry);
                if (!Matches(title, identifier, filter)) continue;
                matches++;
                bool current = entry == selected;
                bool pressed = GUILayout.Toggle(current, new GUIContent(title, identifier), EditorStyles.miniButton);
                if (pressed && !current)
                {
                    GUI.FocusControl(null);
                    select(entry);
                }
            }
            if (matches == 0)
                EditorGUILayout.LabelField(filter.Length == 0 ? "Каталог пуст" : "Ничего не найдено");
        }

        internal static bool Matches(string title, string id, string filter) =>
            filter.Length == 0 ||
            (title ?? "").IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
            (id ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        public static T CopyDraft(T source)
        {
            var draft = UnityEngine.Object.Instantiate(source);
            using var fields = new SerializedObject(draft);
            fields.FindProperty("id").stringValue = "";
            fields.FindProperty("displayName").stringValue += " 1";
            fields.ApplyModifiedPropertiesWithoutUndo();
            return draft;
        }

        internal static bool Changed(T asset, ScriptableObject linked = null) =>
            asset && EditorUtility.IsPersistent(asset) &&
            (EditorUtility.IsDirty(asset) || (linked && EditorUtility.IsDirty(linked)));

        internal static bool CanLeave(T asset, ScriptableObject linked = null)
        {
            if (!Changed(asset, linked)) return true;
            if (!EditorUtility.DisplayDialog("Несохранённые изменения",
                "Правки будут потеряны. Продолжить без сохранения?",
                "Продолжить", "Вернуться")) return false;

            try
            {
                RestoreSaved(linked);
                RestoreSaved(asset);
                return true;
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Не удалось отменить правки", error.Message, "Закрыть");
                return false;
            }
        }

        private static void RestoreSaved(ScriptableObject target)
        {
            if (!target || !EditorUtility.IsPersistent(target) || !EditorUtility.IsDirty(target)) return;
            // Reimport can retain the edited instance when the file on disk hasn't changed.
            string path = AssetDatabase.GetAssetPath(target);
            var saved = UnityEditorInternal.InternalEditorUtility.LoadSerializedFileAndForget(path);
            try
            {
                if (saved.Length != 1 || !saved[0] || saved[0].GetType() != target.GetType())
                    throw new InvalidOperationException($"Не удалось прочитать карточку {path}");
                EditorUtility.CopySerialized(saved[0], target);
                EditorUtility.ClearDirty(target);
            }
            finally
            {
                foreach (var copy in saved)
                    if (copy && !EditorUtility.IsPersistent(copy)) UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        public static bool DrawActions(T asset, bool valid = true, ScriptableObject linked = null, Action refresh = null, bool? canSave = null, Action save = null)
        {
            if (asset == null || !EditorUtility.IsPersistent(asset)) return false;
            using var row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUI.DisabledScope(!valid || !(canSave ?? Changed(asset, linked))))
            {
                if (GUILayout.Button("Сохранить"))
                {
                    GUI.FocusControl(null);
                    if (save != null) { save(); return false; }
                    if (linked) AssetDatabase.SaveAssetIfDirty(linked);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    refresh?.Invoke();
                }
            }
            if (GUILayout.Button("Показать в Project"))
            {
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(asset);
            }
            if (!GUILayout.Button(new GUIContent("Скопировать", "Создать черновик с новым именем. Папка появится после создания."))) return false;
            GUI.FocusControl(null);
            return true;
        }
    }
}
