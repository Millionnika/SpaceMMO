using UnityEditor;
using UnityEngine;
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace SpaceMMO
{
    internal sealed class WeaponEditorWindow : EditorWindow
    {
        private static readonly Type AudioPreview = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly System.Reflection.MethodInfo PlayClip =
            AudioPreview?.GetMethod("PlayPreviewClip", new[] { typeof(AudioClip), typeof(int), typeof(bool) });
        private static readonly System.Reflection.MethodInfo StopClips =
            AudioPreview?.GetMethod("StopAllPreviewClips", Type.EmptyTypes);
        private bool previewStarted;

        private const string ParentFolder = "Assets/Configs";
        private const string WeaponsFolder = ParentFolder + "/Weapons";
        private ItemDefinition item;
        private RailgunConfig weapon;
        private SerializedObject itemProperties, weaponProperties;
        private Vector2 scroll;
        private string error;
        private ItemDefinition[] catalog = Array.Empty<ItemDefinition>();
        private readonly CatalogSidebar<ItemDefinition> sidebar = new();

        [MenuItem("SpaceMMO/Оружие")]
        private static void Open() => GetWindow<WeaponEditorWindow>("Оружие");

        internal static void OpenItem(ItemDefinition entry, bool copy = false)
        {
            var window = GetWindow<WeaponEditorWindow>("Оружие");
            if (window.item != null && !EditorUtility.IsPersistent(window.item)
                && !string.IsNullOrWhiteSpace(window.item.displayName)
                && !EditorUtility.DisplayDialog("Черновик оружия", "Сбросить текущий черновик?", "Сбросить", "Отмена"))
                return;
            if (copy) window.NewDraft(entry);
            else if (entry != null) window.SelectWeapon(entry);
            else window.NewDraft();
        }

        private void OnEnable()
        {
            minSize = new Vector2(560, 320);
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
        }

        private static string DisplayName(ItemDefinition entry) =>
            string.IsNullOrWhiteSpace(entry.displayName) ? entry.name : entry.displayName;

        private void SelectWeapon(ItemDefinition existing)
        {
            if (!CanLeaveWeapon()) return;
            ReleaseDraft();
            item = existing;
            weapon = existing.weapon;
            scroll = Vector2.zero;
            BindProperties();
        }

        private void OnDisable() => ReleaseDraft();

        private void StopPreview()
        {
            if (!previewStarted) return;
            StopClips?.Invoke(null, null);
            previewStarted = false;
        }

        private void ReleaseDraft()
        {
            StopPreview();
            if (editItem) DestroyImmediate(editItem);
            if (editWeapon) DestroyImmediate(editWeapon);
            if (item != null && !EditorUtility.IsPersistent(item)) DestroyImmediate(item);
            if (weapon != null && !EditorUtility.IsPersistent(weapon)) DestroyImmediate(weapon);
        }

        private void NewDraft(ItemDefinition source = null)
        {
            if (!CanLeaveWeapon()) return;
            ReleaseDraft();
            scroll = Vector2.zero;
            item = source != null ? CatalogSidebar<ItemDefinition>.CopyDraft(source) : CreateInstance<ItemDefinition>();
            weapon = source != null && source.weapon != null ? Instantiate(source.weapon) : CreateInstance<RailgunConfig>();
            item.slot = ItemSlot.Weapon;
            item.weapon = weapon;
            BindProperties();
        }

        private ItemDefinition editItem;
        private RailgunConfig editWeapon;

        private bool HasEdits() => editItem && editWeapon && item && weapon &&
            (EditorJsonUtility.ToJson(editItem) != EditorJsonUtility.ToJson(item) ||
             EditorJsonUtility.ToJson(editWeapon) != EditorJsonUtility.ToJson(weapon));

        private bool CanLeaveWeapon() => !HasEdits() ||
            EditorUtility.DisplayDialog("Несохранённые изменения",
                "Правки будут потеряны. Продолжить без сохранения?", "Продолжить", "Вернуться");

        private void SaveEdits()
        {
            Undo.RecordObjects(new UnityEngine.Object[] { item, weapon }, "Сохранить оружие");
            EditorUtility.CopySerializedIfDifferent(editItem, item);
            EditorUtility.CopySerializedIfDifferent(editWeapon, weapon);
            AssetDatabase.SaveAssetIfDirty(weapon);
            AssetDatabase.SaveAssetIfDirty(item);
            RefreshCatalog();
        }

        private void BindProperties()
        {
            if (EditorUtility.IsPersistent(item))
            {
                editItem = Instantiate(item);
                editItem.name = item.name;
                editWeapon = Instantiate(weapon);
                editWeapon.name = weapon.name;
            }
            itemProperties = new SerializedObject(editItem ? editItem : item);
            weaponProperties = new SerializedObject(editWeapon ? editWeapon : weapon);
            error = null;
        }

        private void OnGUI()
        {
            if (item == null || weapon == null) NewDraft();

            using var columns = new EditorGUILayout.HorizontalScope();
            sidebar.Draw(catalog, item, DisplayName, entry => entry.id, SelectWeapon, RefreshCatalog, out bool create, "Создать новое");
            if (create) NewDraft();
            using var details = new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (CatalogSidebar<ItemDefinition>.DrawActions(item, canSave: HasEdits(), save: SaveEdits)) NewDraft(item);
                using (new EditorGUI.DisabledScope(!EditorUtility.IsPersistent(item)))
                    if (GUILayout.Button("Удалить", GUILayout.Width(90)))
                    {
                        DeleteWeapon();
                        GUIUtility.ExitGUI();
                    }
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            itemProperties.Update();
            weaponProperties.Update();
            EditorGUILayout.LabelField("Карточка предмета", EditorStyles.boldLabel);
            Draw(itemProperties, "displayName", "Название");
            Draw(itemProperties, "description", "Описание");
            Draw(itemProperties, "icon", "Иконка 2D (Sprite)");
            Draw(itemProperties, "price", "Цена в кредитах");
            Draw(itemProperties, "rarity", "Редкость");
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
            DrawShotSound();
            Draw(weaponProperties, "weaponPrefab", "Модель орудия (правая)");
            Draw(weaponProperties, "mirroredWeaponPrefab", "Модель орудия (левая)");
            Draw(weaponProperties, "projectileColor", "Цвет снаряда");
            Draw(weaponProperties, "projectileScale", "Масштаб снаряда");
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
            }
            else
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(item.displayName)))
                    if (GUILayout.Button("Сохранить оружие"))
                    {
                        try
                        {
                            SaveNewWeapon(item, weapon);
                            BindProperties();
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

        private void DrawShotSound()
        {
            using var row = new EditorGUILayout.HorizontalScope();
            var sound = weaponProperties.FindProperty("shotSound");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(sound, new GUIContent("Звук выстрела"));
            if (EditorGUI.EndChangeCheck()) StopPreview();
            using (new EditorGUI.DisabledScope(!sound.objectReferenceValue || PlayClip == null))
                if (GUILayout.Button(new GUIContent("▶", "Прослушать выстрел"), GUILayout.Width(33)))
                {
                    StopPreview();
                    PlayClip.Invoke(null, new object[] { (AudioClip)sound.objectReferenceValue, 0, false });
                    previewStarted = true;
                }
            using (new EditorGUI.DisabledScope(!previewStarted))
                if (GUILayout.Button(new GUIContent("■", "Остановить"), GUILayout.Width(33)))
                    StopPreview();
        }

        private void DeleteWeapon()
        {
            string itemPath = AssetDatabase.GetAssetPath(item);
            string configPath = AssetDatabase.GetAssetPath(weapon);
            if (!EditorUtility.DisplayDialog("Удалить оружие?",
                    $"Точно хотите удалить «{DisplayName(item)}»? Файлы будут перемещены в корзину.",
                    "Удалить", "Отмена"))
                return;

            string folder = System.IO.Path.GetDirectoryName(itemPath).Replace('\\', '/');
            bool wholeFolder = folder.StartsWith(WeaponsFolder + "/", StringComparison.Ordinal)
                && itemPath == folder + "/Item.asset" && configPath == folder + "/Combat.asset";
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || path == itemPath || path == configPath) continue;
                if (path.StartsWith(folder + "/", StringComparison.Ordinal)) wholeFolder = false;
                if (AssetDatabase.IsValidFolder(path)) continue;
                var dependencies = AssetDatabase.GetDependencies(path, false);
                if (Array.IndexOf(dependencies, itemPath) >= 0)
                {
                    error = $"Оружие используется в {path}. Снимите ссылку перед удалением.";
                    return;
                }
                if (wholeFolder && Array.IndexOf(dependencies, configPath) >= 0) wholeFolder = false;
            }

            StopPreview();
            if (!AssetDatabase.MoveAssetToTrash(wholeFolder ? folder : itemPath))
            {
                error = "Не удалось переместить оружие в корзину.";
                return;
            }
            item = null;
            weapon = null;
            RefreshCatalog();
            if (catalog.Length > 0) SelectWeapon(catalog[0]);
            else NewDraft();
        }

        private static void Draw(SerializedObject source, string property, string label) =>
            SpaceUnitField.Draw(source.FindProperty(property), new GUIContent(label));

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
            AssetDatabase.SaveAssetIfDirty(weapon);
            AssetDatabase.SaveAssetIfDirty(item);
        }
    }
}
