using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    public sealed class ShipCatalogWindow : EditorWindow
    {
        private const string HullsFolder = "Assets/Configs/Ships";

        private readonly List<HullDefinition> hulls = new List<HullDefinition>();
        private readonly CatalogSidebar<HullDefinition> sidebar = new();
        private bool creating;
        private HullDefinition selected;
        private SerializedObject serialized;
        private string idError;
        private string newName = "";
        private string newClass = "";
        private SpaceScaleClass newScale = SpaceScaleClass.Frigate;
        private float newRadius = SpaceScaleCatalog.Radius(SpaceScaleClass.Frigate);
        private string createError;
        private Vector2 scroll;

        public HullDefinition SelectedHull => selected;

        [MenuItem("SpaceMMO/Корабли")]
        public static void Open()
        {
            Open(null);
        }

        public static void Open(HullDefinition hull)
        {
            var window = GetWindow<ShipCatalogWindow>("Корабли");
            if (hull && window.selected != hull && !CatalogSidebar<HullDefinition>.CanLeave(window.selected)) return;
            window.RefreshHulls(hull);
            if (hull != null) window.creating = false;
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            minSize = new Vector2(560, 320);
            Undo.undoRedoPerformed += OnUndoRedo;
            RefreshHulls(selected);
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            ReleaseCopy();
        }

        private bool Copying => selected != null && !EditorUtility.IsPersistent(selected);

        private void ReleaseCopy()
        {
            if (Copying) DestroyImmediate(selected);
        }

        private void OnUndoRedo()
        {
            if (selected == null)
                return;
            serialized?.Update();
            Repaint();
        }

        private void OnGUI()
        {
            using var columns = new EditorGUILayout.HorizontalScope();
            sidebar.Draw(hulls, creating ? null : selected, DisplayName, hull => hull.id,
                hull =>
                {
                    if (!creating && !CatalogSidebar<HullDefinition>.CanLeave(selected)) return;
                    Select(hull);
                    creating = false;
                    scroll = Vector2.zero;
                },
                () => { if (!Copying) RefreshHulls(selected); }, out bool create);
            if (create && (creating || CatalogSidebar<HullDefinition>.CanLeave(selected)))
            {
                ReleaseCopy();
                creating = true;
                newScale = SpaceScaleClass.Frigate;
                newRadius = SpaceScaleCatalog.Radius(newScale);
                scroll = Vector2.zero;
            }

            using var details = new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true));
            using var content = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = content.scrollPosition;
            if (creating || selected == null)
                DrawNewHull();
            else
            {
                if (CatalogSidebar<HullDefinition>.DrawActions(selected) && CatalogSidebar<HullDefinition>.CanLeave(selected))
                {
                    Select(CatalogSidebar<HullDefinition>.CopyDraft(selected));
                    scroll = Vector2.zero;
                    createError = null;
                }
                if (Copying)
                {
                    EditorGUILayout.LabelField("Черновик копии", EditorStyles.boldLabel);
                    if (createError != null) EditorGUILayout.HelpBox(createError, MessageType.Warning);
                    if (GUILayout.Button("Создать корабль") &&
                        TryCreateHull(null, selected.displayName, selected.shipClass, out var saved, out createError, selected))
                    {
                        RefreshHulls(saved);
                        EditorGUIUtility.PingObject(saved);
                    }
                }
                DrawSelected();
            }
        }

        private static string DisplayName(HullDefinition hull) =>
            string.IsNullOrWhiteSpace(hull.displayName) ? hull.name : hull.displayName;

        private void DrawNewHull()
        {
            EditorGUILayout.LabelField("Новый корабль", EditorStyles.boldLabel);
            newName = EditorGUILayout.TextField("Название", newName);
            newClass = EditorGUILayout.TextField("Класс корабля", newClass);
            ConstructionSizeField.Draw(ref newScale, ref newRadius);
            if (!string.IsNullOrEmpty(createError))
                EditorGUILayout.HelpBox(createError, MessageType.Error);
            if (GUILayout.Button("Создать корабль"))
            {
                if (TryCreateHull(null, newName, newClass, out var created, out createError, scale: newScale, radius: newRadius))
                {
                    newName = newClass = "";
                    createError = null;
                    RefreshHulls(created);
                    creating = false;
                    EditorGUIUtility.PingObject(created);
                    ShowNotification(new GUIContent("Корабль сохранён"));
                }
            }
        }

        private void DrawSelected()
        {
            if (selected == null)
            {
                EditorGUILayout.HelpBox("Выберите корпус или создайте новый.", MessageType.Info);
                return;
            }
            if (serialized == null || serialized.targetObject != selected)
                SetupSerialized();

            serialized.Update();
            EditorGUI.BeginChangeCheck();
            DrawGroups();
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                Repaint();
            }
        }

        private void DrawGroups()
        {
            EditorGUILayout.LabelField("Основное", EditorStyles.boldLabel);
            if (!Copying) DrawIdField();
            Property("displayName", "Название");
            Property("shipClass", "Класс корабля");
            ConstructionSizeField.Draw(serialized);
            Property("description", "Описание");
            Property("portrait", "2D-картинка (Sprite)");
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Префабы и комплектация", EditorStyles.boldLabel);
            Property("hullModel", "Внешний корпус");
            Property("interiorPrefab", "Интерьер");
            Property("startingWeapons", "Стартовое оружие");
            Property("price", "Цена (кредиты)");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Полёт", EditorStyles.boldLabel);
            Property("maxSpeed", "Макс. скорость (км/с)");
            Property("acceleration", "Ускорение (км/с²)");
            Property("braking", "Торможение (км/с²)");
            Property("turnRate", "Скорость поворота (°/с)");
            Property("arrivalRadius", "Радиус прибытия (км)");
            Property("pilotPitchLimit", "Наклон носа (°)");
            Property("pilotBank", "Крен (°)");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Защита", EditorStyles.boldLabel);
            Property("armor", "Прочность корпуса (ед.)");
            Property("shield", "Базовый щит корпуса (ед.)");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Слоты", EditorStyles.boldLabel);
            Property("weaponSlots", "Оружейные слоты (шт.)");
            Property("generalSlots", "Общие слоты генераторов (шт.)");
            Property("specialSlots", "Особые отсеки (шт.)");
            Property("missileSlots", "Слоты ракетомётов (шт.)");
            Property("upgradeSlots", "Слоты модулей улучшения (шт.)");
            Property("controlledTurrets", "Управляемые турели (шт.)");
            Property("maxLockedTargets", "Лимит захваченных целей (шт.)");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Трюм", EditorStyles.boldLabel);
            Property("cargoCapacity", "Вместимость трюма (ед.)");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Экипаж", EditorStyles.boldLabel);
            Property("crewCapacity", "Вместимость экипажа (чел.)");
        }

        private void DrawIdField()
        {
            var property = serialized.FindProperty("id");
            if (property == null)
            {
                EditorGUILayout.HelpBox("Поле id не найдено.", MessageType.Error);
                return;
            }
            string before = property.stringValue;
            EditorGUILayout.PropertyField(property, new GUIContent("ID", property.tooltip));
            if (property.stringValue != before)
            {
                if (IsValidId(property.stringValue, selected))
                {
                    idError = null;
                }
                else
                {
                    property.stringValue = before;
                    idError = "ID должен быть непустым и уникальным среди всех корпусов.";
                }
            }
            if (!string.IsNullOrEmpty(idError))
                EditorGUILayout.HelpBox(idError, MessageType.Error);
        }

        private void Property(string propertyName, string label)
        {
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                EditorGUILayout.HelpBox($"Поле {propertyName} не найдено.", MessageType.Error);
                return;
            }
            SpaceUnitField.Draw(property, new GUIContent(label, property.tooltip), true);
        }

        private void RefreshHulls(HullDefinition keep)
        {
            string[] guids = AssetDatabase.FindAssets("t:HullDefinition", new[] { HullsFolder });
            hulls.Clear();
            foreach (string guid in guids)
            {
                var hull = AssetDatabase.LoadAssetAtPath<HullDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (hull != null)
                    hulls.Add(hull);
            }
            hulls.Sort((a, b) => string.Compare(a.displayName, b.displayName, StringComparison.CurrentCultureIgnoreCase));

            if (keep != null && hulls.Contains(keep))
                selected = keep;
            else if (selected == null || !hulls.Contains(selected))
                selected = hulls.Count > 0 ? hulls[0] : null;

            serialized = selected != null ? new SerializedObject(selected) : null;
            idError = null;
        }

        private void Select(HullDefinition hull)
        {
            if (hull == null)
                return;
            ReleaseCopy();
            selected = hull;
            serialized = new SerializedObject(hull);
            idError = null;
        }

        private void SetupSerialized()
        {
            serialized = new SerializedObject(selected);
            idError = null;
        }

        public static bool TryCreateHull(string id, string displayName, string shipClass,
            out HullDefinition created, out string error, HullDefinition draft = null,
            SpaceScaleClass scale = SpaceScaleClass.Frigate, float? radius = null)
        {
            created = null;
            id = id?.Trim();
            displayName = displayName?.Trim();
            shipClass = shipClass?.Trim();
            if (string.IsNullOrEmpty(id))
                id = Guid.NewGuid().ToString("N");
            if (string.IsNullOrEmpty(displayName))
            {
                error = "Укажите название корпуса.";
                return false;
            }
            if (!IsUniqueId(id, null))
            {
                error = $"ID «{id}» уже используется другим корпусом.";
                return false;
            }

            EnsureHullsFolder();
            string folderName = SafeFileName(displayName);
            if (AssetDatabase.IsValidFolder(HullsFolder + "/" + folderName) ||
                (draft != null && EditorUtility.IsPersistent(draft)))
            {
                error = "Папка уже существует или корпус уже сохранён. Укажите новое название для копии.";
                return false;
            }
            string folderId = AssetDatabase.CreateFolder(HullsFolder, folderName);
            if (string.IsNullOrEmpty(folderId))
            {
                error = "Не удалось создать папку корабля. Проверь название.";
                return false;
            }
            string path = AssetDatabase.GUIDToAssetPath(folderId) + "/Hull.asset";
            var hull = draft != null ? draft : CreateInstance<HullDefinition>();
            if (!draft)
            {
                hull.scaleClass = scale;
                hull.visualRadius = radius ?? SpaceScaleCatalog.Radius(scale);
            }
            hull.id = id;
            hull.displayName = displayName;
            hull.shipClass = shipClass ?? "";
            AssetDatabase.CreateAsset(hull, path);
            AssetDatabase.SaveAssetIfDirty(hull);
            AssetDatabase.Refresh();
            created = hull;
            error = null;
            return true;
        }

        private static bool IsValidId(string id, HullDefinition owner)
        {
            id = id?.Trim();
            if (string.IsNullOrEmpty(id))
                return false;
            return IsUniqueId(id, owner);
        }

        private static bool IsUniqueId(string id, HullDefinition owner)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:HullDefinition"))
            {
                var hull = AssetDatabase.LoadAssetAtPath<HullDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (hull != null && hull != owner && string.Equals(hull.id?.Trim(), id, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }

        private static void EnsureHullsFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Configs"))
                AssetDatabase.CreateFolder("Assets", "Configs");
            if (!AssetDatabase.IsValidFolder(HullsFolder))
                AssetDatabase.CreateFolder("Assets/Configs", "Ships");
        }

        private static string SafeFileName(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            string safe = new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
            safe = safe.Trim(' ', '.', '_');
            return string.IsNullOrEmpty(safe) ? "Ship" : safe;
        }
    }
}
