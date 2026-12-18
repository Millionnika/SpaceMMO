using UnityEditor;
using UnityEngine;
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SpaceMMO
{
    internal sealed class WeaponEditorWindow : EditorWindow
    {
        private const string ParentFolder = "Assets/Configs";
        private const string WeaponsFolder = ParentFolder + "/Weapons";
        private ItemDefinition item;
        private RailgunConfig weapon;
        private SerializedObject itemProperties, weaponProperties;
        private Vector2 scroll;
        private string error;
        private ItemDefinition[] catalog = Array.Empty<ItemDefinition>();
        private string[] catalogNames = Array.Empty<string>();

        [MenuItem("SpaceMMO/Оружие")]
        private static void Open() => GetWindow<WeaponEditorWindow>("Оружие");

        private void OnEnable()
        {
            RefreshCatalog();
            if (catalog.Length > 0) SelectWeapon(catalog[0]);
            else NewDraft();
        }

        private void OnProjectChange()
        {
            RefreshCatalog();
            Repaint();
        }

        private void RefreshCatalog()
        {
            catalog = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ParentFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(entry => entry != null && entry.slot == ItemSlot.Weapon && entry.weapon != null)
                .OrderBy(DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(AssetDatabase.GetAssetPath, StringComparer.Ordinal)
                .ToArray();
            catalogNames = new[] { "Новое оружие" }.Concat(catalog.Select(DisplayName)).ToArray();
        }

        private static string DisplayName(ItemDefinition entry) =>
            string.IsNullOrWhiteSpace(entry.displayName) ? entry.name : entry.displayName;

        private void SelectWeapon(ItemDefinition existing)
        {
            ReleaseDraft();
            item = existing;
            weapon = existing.weapon;
            BindProperties();
        }

        private void OnDisable() => ReleaseDraft();

        private void ReleaseDraft()
        {
            if (item != null && !EditorUtility.IsPersistent(item)) DestroyImmediate(item);
            if (weapon != null && !EditorUtility.IsPersistent(weapon)) DestroyImmediate(weapon);
        }

        private void NewDraft()
        {
            ReleaseDraft();
            item = CreateInstance<ItemDefinition>();
            weapon = CreateInstance<RailgunConfig>();
            item.slot = ItemSlot.Weapon;
            item.weapon = weapon;
            BindProperties();
        }

        private void BindProperties()
        {
            itemProperties = new SerializedObject(item);
            weaponProperties = new SerializedObject(weapon);
            error = null;
        }

        private void OnGUI()
        {
            if (item == null || weapon == null) NewDraft();

            using (new EditorGUILayout.HorizontalScope())
            {
                int current = Array.IndexOf(catalog, item) + 1;
                int next = EditorGUILayout.Popup("Оружие", current, catalogNames);
                if (next != current)
                {
                    if (next == 0) NewDraft();
                    else SelectWeapon(catalog[next - 1]);
                }
                if (GUILayout.Button("Обновить", GUILayout.Width(80)))
                    RefreshCatalog();
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            itemProperties.Update();
            weaponProperties.Update();
            EditorGUILayout.LabelField("Карточка предмета", EditorStyles.boldLabel);
            Draw(itemProperties, "displayName", "Название");
            Draw(itemProperties, "description", "Описание");
            Draw(itemProperties, "icon", "Иконка 2D (Sprite)");
            Draw(itemProperties, "price", "Цена в кредитах");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Боевые параметры", EditorStyles.boldLabel);
            Draw(weaponProperties, "damage", "Урон за выстрел");
            Draw(weaponProperties, "reload", "Перезарядка (с)");
            Draw(weaponProperties, "range", "Дальность (км)");
            Draw(weaponProperties, "accuracy", "Точность (0–1)");
            Draw(weaponProperties, "travel", "Время полёта снаряда (с)");
            Draw(weaponProperties, "fireMode", "Режим огня");
            Draw(weaponProperties, "bonusDescription", "Описание бонуса");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Звук и эффекты", EditorStyles.boldLabel);
            Draw(weaponProperties, "shotSound", "Звук выстрела");
            Draw(weaponProperties, "projectilePrefab", "Префаб снаряда");
            Draw(weaponProperties, "muzzlePrefab", "Эффект у ствола");
            Draw(weaponProperties, "impactPrefab", "Эффект попадания");
            itemProperties.ApplyModifiedProperties();
            weaponProperties.ApplyModifiedProperties();
            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            bool saved = EditorUtility.IsPersistent(item);
            if (saved)
            {
                EditorGUILayout.LabelField(AssetDatabase.GetAssetPath(item), EditorStyles.miniLabel);
                if (GUILayout.Button("Сохранить изменения"))
                {
                    AssetDatabase.SaveAssets();
                    RefreshCatalog();
                }
                if (GUILayout.Button("Новое оружие")) NewDraft();
            }
            else
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(item.displayName)))
                    if (GUILayout.Button("Создать оружие"))
                    {
                        try
                        {
                            SaveNewWeapon(item, weapon);
                            RefreshCatalog();
                            EditorGUIUtility.PingObject(item);
                        }
                        catch (InvalidOperationException failure)
                        {
                            error = failure.Message;
                        }
                    }
            }
        }

        private static void Draw(SerializedObject source, string property, string label) =>
            EditorGUILayout.PropertyField(source.FindProperty(property), new GUIContent(label));

        internal static void SaveNewWeapon(ItemDefinition item, RailgunConfig weapon)
        {
            string folderName = Regex.Replace(item.displayName.Trim(), @"[^\p{L}\p{Nd} _-]", "_").Trim(' ', '_');
            if (string.IsNullOrEmpty(folderName))
                throw new InvalidOperationException("В названии нужна хотя бы одна буква или цифра.");
            if (!AssetDatabase.IsValidFolder(WeaponsFolder) &&
                string.IsNullOrEmpty(AssetDatabase.CreateFolder(ParentFolder, "Weapons")))
                throw new InvalidOperationException("Не удалось создать папку оружия.");

            string requestedPath = WeaponsFolder + "/" + folderName;
            if (AssetDatabase.IsValidFolder(requestedPath))
                throw new InvalidOperationException("Папка с таким названием уже есть. Открой существующее оружие или измени название.");

            string folderId = AssetDatabase.CreateFolder(WeaponsFolder, folderName);
            if (string.IsNullOrEmpty(folderId))
                throw new InvalidOperationException("Не удалось создать папку оружия. Проверь название.");

            string folder = AssetDatabase.GUIDToAssetPath(folderId);
            item.id = Guid.NewGuid().ToString("N");
            item.slot = ItemSlot.Weapon;
            item.weapon = weapon;
            AssetDatabase.CreateAsset(weapon, folder + "/Combat.asset");
            AssetDatabase.CreateAsset(item, folder + "/Item.asset");
            AssetDatabase.SaveAssets();
        }
    }
}
