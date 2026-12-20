using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed class MobCatalogWindow : EditorWindow
    {
        private const string Root = "Assets/Configs/Mobs";
        private readonly CatalogSidebar<MobDefinition> sidebar = new();
        private MobDefinition[] catalog = Array.Empty<MobDefinition>();
        private MobDefinition selected;
        private Editor editor;
        private Vector2 scroll;
        private string error;

        [MenuItem("SpaceMMO/Мобы")]
        private static void Open() => GetWindow<MobCatalogWindow>("Мобы");

        private void OnEnable()
        {
            minSize = new Vector2(700, 360);
            Refresh();
            Select(catalog.FirstOrDefault());
        }

        private void OnProjectChange()
        {
            Refresh();
            Repaint();
        }

        private void Refresh()
        {
            catalog = AssetDatabase.FindAssets("t:MobDefinition", new[] { "Assets/Configs" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MobDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).OrderBy(m => m.displayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        private void OnDisable() => Release();

        private void Release()
        {
            if (editor != null) DestroyImmediate(editor);
            if (selected != null && !EditorUtility.IsPersistent(selected)) DestroyImmediate(selected);
        }

        private void Select(MobDefinition mob)
        {
            if (!CatalogSidebar<MobDefinition>.CanLeave(selected)) return;
            if (selected != null && !EditorUtility.IsPersistent(selected) && EditorUtility.IsDirty(selected)
                && !EditorUtility.DisplayDialog("Черновик моба", "Сбросить несохранённый черновик?", "Сбросить", "Отмена"))
                return;
            Release();
            selected = mob != null ? mob : CreateInstance<MobDefinition>();
            editor = Editor.CreateEditor(selected);
            error = null;
            scroll = Vector2.zero;
        }

        private void OnGUI()
        {
            if (selected == null) Select(null);
            using var columns = new EditorGUILayout.HorizontalScope();
            sidebar.Draw(catalog, selected, m => m.displayName, m => m.id, Select, Refresh, out bool create);
            if (create) Select(null);
            using var details = new EditorGUILayout.VerticalScope();
            if (CatalogSidebar<MobDefinition>.DrawActions(selected, !string.IsNullOrWhiteSpace(selected.displayName), refresh: Refresh))
                Select(CatalogSidebar<MobDefinition>.CopyDraft(selected));
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                editor.OnInspectorGUI();
            }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            if (EditorUtility.IsPersistent(selected)) return;
            using var disabled = new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(selected.displayName));
            if (!GUILayout.Button("Создать моба")) return;
            GUI.FocusControl(null);
            try
            {
                CreateMob(selected);
                AssetDatabase.SaveAssetIfDirty(selected);
                error = null;
                Refresh();
                EditorGUIUtility.PingObject(selected);
            }
            catch (InvalidOperationException failure) { error = failure.Message; }
        }

        internal static void CreateMob(MobDefinition mob)
        {
            string name = Regex.Replace(mob.displayName.Trim(), @"[^\p{L}\p{Nd} _-]", "_").Trim(' ', '_', '-');
            if (name.Length == 0) throw new InvalidOperationException("Введите название с буквами или цифрами.");
            if (!AssetDatabase.IsValidFolder(Root) && string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Configs", "Mobs")))
                throw new InvalidOperationException("Не удалось создать папку Mobs.");
            if (AssetDatabase.IsValidFolder(Root + "/" + name))
                throw new InvalidOperationException("Такая папка уже есть. Выберите другое название.");
            string guid = AssetDatabase.CreateFolder(Root, name);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Не удалось создать папку моба.");
            mob.id = Guid.NewGuid().ToString("N");
            AssetDatabase.CreateAsset(mob, AssetDatabase.GUIDToAssetPath(guid) + "/" + name + ".asset");
        }
    }
}
