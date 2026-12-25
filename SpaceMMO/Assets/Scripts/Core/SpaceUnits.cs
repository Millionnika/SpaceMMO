using TMPro;
using UnityEngine;

namespace SpaceMMO
{
    public static class SpaceUnits
    {
        public const float Metres = 100f;
        public const float Kilometres = Metres / 1000f;

        public static string Distance(float units)
        {
            int m = Mathf.RoundToInt(units * Metres);
            return Mathf.Abs(m) < 1000 ? $"{m} м" : $"{m / 1000f:0.0} км";
        }

        public static void SetDistance(TMP_Text text, float units)
        {
            int m = Mathf.RoundToInt(units * Metres);
            if (m < 1000) text.SetText("{0} м", m);
            else text.SetText("{0:1} км", m / 1000f);
        }
    }
}
