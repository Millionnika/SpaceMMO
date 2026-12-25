using System;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace SpaceMMO
{
    [CustomEditor(typeof(MobDefinition))]
    internal sealed class MobCardEditor : Editor
    {
        private bool stats = true, behavior = true, weapons = true, rewards = true;

        private void Field(string key, string label, string tip) =>
            SpaceUnitField.Draw(serializedObject.FindProperty(key), new GUIContent(label, tip));

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var mob = (MobDefinition)target;
            if (EditorUtility.IsPersistent(mob))
                EditorGUILayout.SelectableLabel(mob.id, EditorStyles.miniLabel, GUILayout.Height(18));
            Field("displayName", "Название", "Отображается в обзоре целей.");
            Field("description", "Описание", "Краткая справка о противнике.");
            Field("prefab", "3D-модель", "Префаб внешнего вида корабля.");
            var radius = serializedObject.FindProperty("visualRadius");
            EditorGUI.BeginChangeCheck();
            float size = EditorGUILayout.FloatField(new GUIContent("Размер корабля (км)",
                "Визуальный размер корабля по самой длинной стороне. 0 — размер прототипа (310 м)."),
                radius.floatValue * 2f * SpaceUnits.Kilometres);
            if (EditorGUI.EndChangeCheck()) radius.floatValue = Mathf.Max(0f, size) * .5f / SpaceUnits.Kilometres;
            Field("icon", "Иконка 2D", "Спрайт для интерфейса.");
            Field("faction", "Фракция", "Например, Пираты.");
            Field("level", "Уровень", "Уровень сложности противника.");
            Field("rank", "Ранг", "Категория противника без автоматических бонусов.");

            if (stats = EditorGUILayout.Foldout(stats, "Защита и полёт", true))
            {
                Field("armor", "Броня", "Запас прочности без щита.");
                Field("shield", "Щит", "0 — без щита.");
                Field("rechargeDelay", "Задержка (с)", "Время после попадания до начала регенерации.");
                Field("rechargePerSecond", "Регенерация (ед/с)", "Очки щита за секунду.");
                Field("speed", "Скорость (км/с)", "Максимальная скорость полёта.");
                Field("acceleration", "Ускорение (км/с²)", "Прирост скорости за секунду.");
                Field("turnRate", "Поворот (°/с)", "Максимальная скорость разворота.");
                Field("evasion", "Уклонение (%)", "Вероятность уклониться от попадания.");
            }
            if (behavior = EditorGUILayout.Foldout(behavior, "Поведение", true))
            {
                Field("disposition", "Отношение", "Агрессивный атакует первым. Нейтральный отвечает на атаку. Мирный избегает боя.");
                Field("tactic", "Тактика", "Манёвр во время боя.");
                Field("detectionRange", "Обнаружение (км)", "Радиус поиска целей.");
                Field("pursuitRange", "Погоня (км)", "Предельное удаление от места начала погони.");
                Field("preferredRange", "Дистанция боя (км)", "Желаемая дистанция до цели.");
                Field("fleeBelow", "Побег (%)", "Остаток брони для отступления. 0 — не отступать.");
            }
            if (weapons = EditorGUILayout.Foldout(weapons, "Вооружение", true))
            {
                Field("damageMultiplier", "Множитель урона", "1 — базовый урон. Звук и эффекты берутся из оружия.");
                Rows(true);
            }
            if (rewards = EditorGUILayout.Foldout(rewards, "Награда и лут", true))
            {
                Field("experience", "Опыт", "Гарантированная награда за уничтожение.");
                Field("credits", "Кредиты", "Гарантированная сумма за уничтожение.");
                EditorGUILayout.HelpBox("Шансы независимы. Для фиксированного количества укажите одинаковые мин. и макс. Шаг шанса — 0,01%.", MessageType.Info);
                Rows(false);
            }
            serializedObject.ApplyModifiedProperties();
        }

        private void Rows(bool gun)
        {
            var rows = serializedObject.FindProperty(gun ? "weapons" : "loot");
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(gun ? "Оружие" : "Предмет", EditorStyles.miniBoldLabel);
                GUILayout.Label(gun ? "Кол-во" : "Мин.", GUILayout.Width(48));
                if (!gun)
                {
                    GUILayout.Label("Макс.", GUILayout.Width(48));
                    GUILayout.Label("Шанс, %", GUILayout.Width(68));
                }
                GUILayout.Space(26);
            }
            int remove = -1;
            for (int i = 0; i < rows.arraySize; i++)
            {
                var row = rows.GetArrayElementAtIndex(i);
                var reference = row.FindPropertyRelative("item");
                using var line = new EditorGUILayout.HorizontalScope();
                var item = (ItemDefinition)reference.objectReferenceValue;
                var rect = GUILayoutUtility.GetRect(60, 19, GUILayout.ExpandWidth(true));
                var label = new GUIContent(item == null ? "Выбрать…" : item.displayName,
                    item != null && item.icon != null ? item.icon.texture : null,
                    item == null ? "Нажмите или перетащите карточку предмета" : AssetDatabase.GetAssetPath(item));
                if (GUI.Button(rect, label, EditorStyles.popup))
                {
                    string path = reference.propertyPath;
                    new ItemPicker(gun, chosen =>
                    {
                        if (this == null || target == null) return;
                        serializedObject.Update();
                        var field = serializedObject.FindProperty(path);
                        if (field == null) return;
                        field.objectReferenceValue = chosen;
                        serializedObject.ApplyModifiedProperties();
                        Repaint();
                    }).Show(rect);
                }
                var e = Event.current;
                if (rect.Contains(e.mousePosition) && (e.type == EventType.DragUpdated || e.type == EventType.DragPerform))
                {
                    var dragged = DragAndDrop.objectReferences.FirstOrDefault() as ItemDefinition;
                    bool valid = Accept(dragged, gun);
                    DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Link : DragAndDropVisualMode.Rejected;
                    if (valid && e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        reference.objectReferenceValue = dragged;
                    }
                    e.Use();
                }
                var min = row.FindPropertyRelative(gun ? "count" : "min");
                min.intValue = Mathf.Max(1, EditorGUILayout.IntField(min.intValue, GUILayout.Width(48)));
                if (!gun)
                {
                    var max = row.FindPropertyRelative("max");
                    max.intValue = Mathf.Max(min.intValue, EditorGUILayout.IntField(max.intValue, GUILayout.Width(48)));
                    var chance = row.FindPropertyRelative("chance");
                    float percent = EditorGUILayout.FloatField(chance.intValue / 100f, GUILayout.Width(68));
                    chance.intValue = Mathf.RoundToInt(Mathf.Clamp(percent, 0, 100) * 100);
                }
                if (GUILayout.Button("×", GUILayout.Width(24))) remove = i;
            }
            if (remove >= 0) rows.DeleteArrayElementAtIndex(remove);
            if (!GUILayout.Button(gun ? "+ Добавить оружие" : "+ Добавить предмет")) return;
            int index = rows.arraySize++;
            var added = rows.GetArrayElementAtIndex(index);
            added.FindPropertyRelative("item").objectReferenceValue = null;
            added.FindPropertyRelative(gun ? "count" : "min").intValue = 1;
            if (gun) return;
            added.FindPropertyRelative("max").intValue = 1;
            added.FindPropertyRelative("chance").intValue = LootEntry.FullChance;
        }

        private static bool Accept(ItemDefinition item, bool gun) =>
            item != null && (!gun || (item.slot == ItemSlot.Weapon && item.weapon != null));

        private sealed class ItemPicker : AdvancedDropdown
        {
            private readonly bool gun;
            private readonly Action<ItemDefinition> choose;

            public ItemPicker(bool gun, Action<ItemDefinition> choose) : base(new AdvancedDropdownState())
            {
                this.gun = gun;
                this.choose = choose;
                minimumSize = new Vector2(260, 260);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem(gun ? "Оружие" : "Предметы");
                var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Configs" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(i => Accept(i, gun)).OrderBy(i => i.displayName);
                foreach (var item in items) root.AddChild(new Choice(item));
                return root;
            }

            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (item is Choice choice) choose(choice.Value);
            }

            private sealed class Choice : AdvancedDropdownItem
            {
                public readonly ItemDefinition Value;
                public Choice(ItemDefinition item) : base(item.displayName) => Value = item;
            }
        }
    }
}
