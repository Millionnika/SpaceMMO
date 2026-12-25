using UnityEditor;
using UnityEngine;

namespace SpaceMMO
{
    internal static class SpaceUnitField
    {
        public static void Draw(SerializedProperty property, GUIContent label, bool children = false)
        {
            if (property.propertyType != SerializedPropertyType.Float || !label.text.Contains("км"))
            {
                EditorGUILayout.PropertyField(property, label, children);
                return;
            }
            float value = Edit(property.floatValue, label);
            if (value != property.floatValue) property.floatValue = value;
        }

        public static float Edit(float units, GUIContent label, params GUILayoutOption[] options)
        {
            EditorGUI.BeginChangeCheck();
            float km = EditorGUILayout.FloatField(label, units * SpaceUnits.Kilometres, options);
            return EditorGUI.EndChangeCheck() ? km / SpaceUnits.Kilometres : units;
        }
    }
}
