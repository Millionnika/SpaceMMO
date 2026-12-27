using System;
using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    internal static class ShipClassField
    {
        private static readonly GUIContent Label = new("Класс корабля",
            "Определяет значок в обзоре. Размер и характеристики задаются отдельно.");

        private static readonly GUIContent[] Options = Array.ConvertAll(ShipClassCatalog.Names, name => new GUIContent(name));

        public static string Draw(string value)
        {
            int current = ShipClassCatalog.Index(value);
            int next = EditorGUILayout.Popup(Label, current, Options);
            return next != current ? ShipClassCatalog.Names[next] : value;
        }

        public static void Draw(SerializedObject card)
        {
            var field = card.FindProperty("shipClass");
            string value = Draw(field.stringValue);
            if (value != field.stringValue) field.stringValue = value;
        }
    }

    internal static class ConstructionSizeField
    {
        private sealed class Presets
        {
            public readonly SpaceScaleClass[] Classes;
            public readonly GUIContent[] Labels;

            public Presets(params (SpaceScaleClass kind, string name)[] entries)
            {
                Classes = Array.ConvertAll(entries, e => e.kind);
                Labels = Array.ConvertAll(entries, e => new GUIContent(
                    $"{e.name}  ·  {Length(SpaceScaleCatalog.Radius(e.kind))}"));
            }
        }

        private static readonly Presets Ships = new(
            (SpaceScaleClass.SmallDrone, "Малый дрон"), (SpaceScaleClass.Drone, "Дрон"),
            (SpaceScaleClass.Fighter, "Истребитель"), (SpaceScaleClass.Corvette, "Корвет"),
            (SpaceScaleClass.Frigate, "Фрегат"), (SpaceScaleClass.Destroyer, "Эсминец"),
            (SpaceScaleClass.Cruiser, "Крейсер"), (SpaceScaleClass.Battleship, "Линкор"),
            (SpaceScaleClass.Carrier, "Авианосец"), (SpaceScaleClass.Dreadnought, "Дредноут"));

        private static readonly Presets Objects = new(
            (SpaceScaleClass.Asteroid, "Астероид"), (SpaceScaleClass.Gate, "Врата"),
            (SpaceScaleClass.Station, "Станция"), (SpaceScaleClass.Nebula, "Туманность"),
            (SpaceScaleClass.Moon, "Луна"), (SpaceScaleClass.Planet, "Планета"),
            (SpaceScaleClass.Star, "Звезда"));

        private static readonly GUIContent ClassLabel = new("Класс размера",
            "Выбор подставит рекомендуемый размер. Класс корабля, тип объекта и характеристики сохранятся.");
        private static readonly GUIContent SizeLabel = new("Размер конструкции",
            "Радиус в единицах игры. Умножьте на 200, чтобы получить полный размер в метрах. Например, 1,5 даёт 300 м.");

        private static string Length(float radius)
        {
            float metres = 2f * radius * SpaceUnits.Metres;
            return metres >= 1000 ? $"{metres / 1000:0.###} км" : $"{metres:0.##} м";
        }

        public static void Draw(SerializedObject card)
        {
            bool body = card.targetObject is SpaceObjectDefinition;
            var kind = card.FindProperty("scaleClass");
            var value = card.FindProperty(body ? "radius" : "visualRadius");
            var selected = (SpaceScaleClass)kind.intValue;
            float radius = value.floatValue;
            EditorGUI.BeginChangeCheck();
            Draw(ref selected, ref radius, body, card.targetObject is MobDefinition);
            if (!EditorGUI.EndChangeCheck()) return;
            kind.intValue = (int)selected;
            value.floatValue = radius;
            if (body) card.FindProperty("recommendedRadius").floatValue = SpaceScaleCatalog.Radius(selected);
        }

        public static void Draw(ref SpaceScaleClass kind, ref float radius, bool body = false, bool mob = false)
        {
            var presets = body ? Objects : Ships;
            int current = Array.IndexOf(presets.Classes, kind);
            int next = EditorGUILayout.Popup(ClassLabel, current, presets.Labels);
            if (next >= 0 && next != current)
            {
                kind = presets.Classes[next];
                radius = SpaceScaleCatalog.Radius(kind);
            }
            float recommended = SpaceScaleCatalog.Radius(kind);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                float input = EditorGUILayout.FloatField(SizeLabel, radius);
                if (EditorGUI.EndChangeCheck() && float.IsFinite(input)) radius = Mathf.Max(0, input);
                using (new EditorGUI.DisabledScope(next < 0 || Mathf.Approximately(radius, recommended)))
                    if (GUILayout.Button("По классу", GUILayout.Width(86)))
                    {
                        GUI.FocusControl(null);
                        radius = recommended;
                        GUI.changed = true;
                    }
            }
            string size = radius > 0 ? Length(radius) : mob ? "310 м (прототип)" : "как у префаба";
            EditorGUILayout.LabelField($"Полный размер · {size}     Рекомендация · {recommended:0.##}", EditorStyles.miniLabel);
        }
    }
}
