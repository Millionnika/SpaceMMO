using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed class ItemCatalogWindow : EditorWindow
    {
        private const string Root = "Assets/Configs/Items";
        private static readonly string[] Filters = { "Все", "Ресурсы", "Руда", "Чертежи", "Модули", "Оружие" };
        private readonly CatalogSidebar<ItemDefinition> sidebar = new();
        private ItemDefinition[] items = Array.Empty<ItemDefinition>();
        private ItemDefinition selected;
        private SerializedObject fields;
        private Vector2 scroll;
        private int filter;
        private string error;

        [MenuItem("SpaceMMO/Предметы")]
        private static void Open() => GetWindow<ItemCatalogWindow>("Предметы");

        private void OnEnable()
        {
            minSize = new Vector2(600, 340);
            Refresh();
            Select(items.FirstOrDefault());
        }

        private void OnProjectChange()
        {
            Refresh();
            Repaint();
        }

        private void Refresh()
        {
            items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Configs" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(i => i != null && (filter == 0 || (int)i.Category == filter - 1))
                .OrderBy(Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        private static string Title(ItemDefinition i) =>
            string.IsNullOrWhiteSpace(i.displayName) ? i.name : i.displayName;

        private void OnDisable() => ReleaseSelection();

        private void ReleaseSelection()
        {
            fields?.Dispose();
            if (selected != null && !EditorUtility.IsPersistent(selected)) DestroyImmediate(selected);
        }

        private void Select(ItemDefinition item) => Select(item, false);

        private void Select(ItemDefinition item, bool confirmed)
        {
            if (!confirmed && !CatalogSidebar<ItemDefinition>.CanLeave(selected)) return;
            ReleaseSelection();
            selected = item != null ? item : CreateInstance<ItemDefinition>();
            fields = new SerializedObject(selected);
            if (item == null && filter > 0 && filter <= (int)ItemCategory.Module + 1)
            {
                if (filter == (int)ItemCategory.Module + 1) selected.slot = ItemSlot.General;
                else fields.FindProperty("cargoType").enumValueIndex = filter - 1;
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            error = null;
            scroll = Vector2.zero;
        }

        private void OnGUI()
        {
            if (selected == null) Select(null);
            int next = GUILayout.Toolbar(filter, Filters);
            if (next != filter && CatalogSidebar<ItemDefinition>.CanLeave(selected))
            {
                filter = next;
                Refresh();
                if (EditorUtility.IsPersistent(selected)) Select(items.FirstOrDefault(), true);
            }
            using var columns = new EditorGUILayout.HorizontalScope();
            sidebar.Draw(items, selected, Title, i => i.id, Select, Refresh, out bool create);
            if (create)
            {
                if (filter == (int)ItemCategory.Weapon + 1) WeaponEditorWindow.OpenItem(null);
                else Select(null);
            }
            using var details = new EditorGUILayout.VerticalScope();
            if (CatalogSidebar<ItemDefinition>.DrawActions(selected, !string.IsNullOrWhiteSpace(selected.displayName) && selected.BlueprintResult != selected, refresh: Refresh))
            {
                if (selected.Category == ItemCategory.Weapon)
                    WeaponEditorWindow.OpenItem(selected, true);
                else Select(CatalogSidebar<ItemDefinition>.CopyDraft(selected));
            }
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                ItemCardEditor.Draw(fields);
            }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            if (EditorUtility.IsPersistent(selected)) return;
            using var disabled = new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(selected.displayName)
                || selected.BlueprintResult == selected);
            if (!GUILayout.Button("Создать предмет")) return;
            try
            {
                CreateItem(selected);
                AssetDatabase.SaveAssetIfDirty(selected);
                error = null;
                if (filter != 0 && filter != (int)selected.Category + 1) filter = 0;
                Refresh();
                EditorGUIUtility.PingObject(selected);
            }
            catch (InvalidOperationException failure) { error = failure.Message; }
        }

        internal static void CreateItem(ItemDefinition item)
        {
            string name = Regex.Replace(item.displayName.Trim(), @"[^\p{L}\p{Nd} _-]", "_").Trim(' ', '_', '-');
            if (name.Length == 0) throw new InvalidOperationException("Введите название с буквами или цифрами.");
            if (AssetDatabase.IsValidFolder(Root + "/" + name))
                throw new InvalidOperationException("Такая папка уже есть. Выберите другое название.");
            string guid = AssetDatabase.CreateFolder(Root, name);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Не удалось создать папку предмета.");
            item.id = Guid.NewGuid().ToString("N");
            AssetDatabase.CreateAsset(item, AssetDatabase.GUIDToAssetPath(guid) + "/" + name + ".asset");
        }
    }

    [CustomEditor(typeof(ItemDefinition))]
    internal sealed class ItemCardEditor : Editor
    {
        private static readonly string[] Types = { "Ресурс", "Руда", "Чертёж", "Модуль" };
        private static readonly string[] Slots = { "Двигатель", "Ускоритель", "Щит", "Общий" };

        public override void OnInspectorGUI() => Draw(serializedObject);

        internal static void Draw(SerializedObject data)
        {
            data.Update();
            var item = (ItemDefinition)data.targetObject;
            void Field(string key, string label, string tip) =>
                SpaceUnitField.Draw(data.FindProperty(key), new GUIContent(label, tip));

            if (EditorUtility.IsPersistent(item))
                EditorGUILayout.SelectableLabel(item.id, EditorStyles.miniLabel, GUILayout.Height(18));
            Field("displayName", "Название", "Отображается в инвентаре и торговле.");
            Field("description", "Описание", "Краткая подсказка об использовании.");
            Field("icon", "Иконка 2D", "Перетащите спрайт для ячейки инвентаря.");
            Field("price", "Цена в кредитах", "Базовая цена одной единицы.");
            using (new EditorGUILayout.HorizontalScope())
            {
                Field("rarity", "Редкость", "Определяет цвет предмета. Шанс выпадения задаётся отдельно.");
                EditorGUI.DrawRect(GUILayoutUtility.GetRect(18, 16, GUILayout.Width(18)), item.RarityColor);
            }

            if (item.Category == ItemCategory.Weapon)
            {
                Field("weapon", "Оружие", "Настройки стрельбы и эффектов.");
                if (item.weapon != null && GUILayout.Button("Открыть параметры оружия"))
                    WeaponEditorWindow.OpenItem(item);
            }
            else
            {
                int type = EditorGUILayout.Popup("Тип предмета", (int)item.Category, Types);
                if (!EditorUtility.IsPersistent(item))
                    EditorGUILayout.HelpBox("Для создания оружия откройте SpaceMMO → Оружие.", MessageType.Info);
                var slot = data.FindProperty("slot");
                if (type == (int)ItemCategory.Module)
                {
                    int index = Mathf.Max(0, slot.enumValueIndex - (int)ItemSlot.Engine);
                    slot.enumValueIndex = (int)ItemSlot.Engine + EditorGUILayout.Popup("Слот", index, Slots);
                    Field("speedBonus", "Скорость, км/с", "Прибавка к максимальной скорости.");
                    Field("accelerationBonus", "Ускорение, км/с²", "Прибавка к ускорению.");
                    Field("shieldBonus", "Щит", "Дополнительные очки щита.");
                    Field("armorBonus", "Броня", "Дополнительные очки брони.");
                }
                else
                {
                    slot.enumValueIndex = (int)ItemSlot.None;
                    data.FindProperty("cargoType").enumValueIndex = type;
                    Field("stackLimit", "Штук в ячейке", "1 — каждая единица занимает отдельную ячейку.");
                    if (type == (int)ItemCategory.Blueprint)
                    {
                        Field("blueprintResult", "Результат", "Перетащите карточку создаваемого предмета, например оружия.");
                        var result = data.FindProperty("blueprintResult");
                        if (result.objectReferenceValue == item)
                        {
                            result.objectReferenceValue = null;
                            Debug.LogWarning("Чертёж не может создавать сам себя.", item);
                        }
                    }
                }
            }
            data.ApplyModifiedProperties();
        }
    }
}
