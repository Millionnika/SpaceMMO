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
        private const string HullsFolder = "Assets/Configs/Hulls";

        private readonly List<HullDefinition> hulls = new List<HullDefinition>();
        private string[] hullNames = Array.Empty<string>();
        private int selectedIndex = -1;
        private HullDefinition selected;
        private SerializedObject serialized;
        private string idError;
        private string newName = "";
        private string newClass = "";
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
            window.RefreshHulls(hull);
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            RefreshHulls(selected);
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            if (selected == null)
                return;
            serialized?.Update();
            AssetDatabase.SaveAssets();
            Repaint();
        }

        private void OnGUI()
        {
            DrawSelection();
            EditorGUILayout.Space(8);
            DrawNewHull();
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Параметры корабля", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawSelected();
            EditorGUILayout.EndScrollView();
        }

        private void DrawSelection()
        {
            EditorGUILayout.LabelField("Корпуса кораблей", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (hulls.Count > 0)
                {
                    int index = EditorGUILayout.Popup("Корабль", selectedIndex, hullNames);
                    if (index != selectedIndex)
                        Select(hulls[index]);
                }
                else
                {
                    EditorGUILayout.LabelField("Корпус", "Нет ассетов");
                }
                if (GUILayout.Button("Обновить", GUILayout.Width(80)))
                    RefreshHulls(selected);
            }
        }

        private void DrawNewHull()
        {
            EditorGUILayout.LabelField("Новый корабль", EditorStyles.boldLabel);
            newName = EditorGUILayout.TextField("Название", newName);
            newClass = EditorGUILayout.TextField("Класс", newClass);
            if (!string.IsNullOrEmpty(createError))
                EditorGUILayout.HelpBox(createError, MessageType.Error);
            if (GUILayout.Button("Создать корабль"))
            {
                if (TryCreateHull(null, newName, newClass, out var created, out createError))
                {
                    newName = newClass = "";
                    createError = null;
                    RefreshHulls(created);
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
                AssetDatabase.SaveAssets();
            }
        }

        private void DrawGroups()
        {
            EditorGUILayout.LabelField("Основное", EditorStyles.boldLabel);
            DrawIdField();
            Property("displayName", "Название");
            Property("shipClass", "Класс");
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
            EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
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
            hullNames = hulls.Select(h => string.IsNullOrEmpty(h.displayName) ? h.name : h.displayName).ToArray();

            if (keep != null && hulls.Contains(keep))
                selected = keep;
            else if (selected == null || !hulls.Contains(selected))
                selected = hulls.Count > 0 ? hulls[0] : null;

            selectedIndex = selected != null ? hulls.IndexOf(selected) : -1;
            serialized = selected != null ? new SerializedObject(selected) : null;
            idError = null;
        }

        private void Select(HullDefinition hull)
        {
            if (hull == null)
                return;
            selected = hull;
            selectedIndex = hulls.IndexOf(hull);
            serialized = new SerializedObject(hull);
            idError = null;
        }

        private void SetupSerialized()
        {
            serialized = new SerializedObject(selected);
            idError = null;
        }

        public static bool TryCreateHull(string id, string displayName, string shipClass,
            out HullDefinition created, out string error)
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
            string folderId = AssetDatabase.CreateFolder(HullsFolder, folderName);
            if (string.IsNullOrEmpty(folderId))
            {
                error = "Не удалось создать папку корабля. Проверь название.";
                return false;
            }
            string path = AssetDatabase.GUIDToAssetPath(folderId) + "/Hull.asset";
            var hull = CreateInstance<HullDefinition>();
            hull.id = id;
            hull.displayName = displayName;
            hull.shipClass = shipClass ?? "";
            AssetDatabase.CreateAsset(hull, path);
            AssetDatabase.SaveAssets();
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
                AssetDatabase.CreateFolder("Assets/Configs", "Hulls");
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
