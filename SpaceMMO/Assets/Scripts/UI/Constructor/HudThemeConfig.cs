using TMPro;
using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Единая палитра и параметры стиля EVE-интерфейса для конструктора меню и HUD на сцене.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceMMO/HUD Theme")]
    public sealed class HudThemeConfig : ScriptableObject
    {
        [Header("Typography")]
        public TMP_FontAsset font;

        [Header("Backgrounds")]
        public Color backdrop = new Color(0.015f, 0.035f, 0.06f, 0.78f);
        public Color panelBg = new Color(0.03f, 0.07f, 0.11f, 0.94f);
        public Color subPanelBg = new Color(0.045f, 0.095f, 0.145f, 0.92f);
        public Color headerBg = new Color(0.07f, 0.24f, 0.34f, 0.96f);
        public Color subHeaderBg = new Color(0.08f, 0.16f, 0.23f, 0.95f);

        [Header("Buttons & Borders")]
        public Color buttonIdle = new Color(0.055f, 0.12f, 0.18f, 0.96f);
        public Color buttonHover = new Color(0.095f, 0.27f, 0.36f, 0.98f);
        public Color buttonActive = new Color(0.07f, 0.36f, 0.42f, 0.98f);
        public Color dangerIdle = new Color(0.18f, 0.065f, 0.07f, 0.96f);
        public Color dangerHover = new Color(0.36f, 0.11f, 0.11f, 0.98f);
        public Color borderIdle = new Color(0.17f, 0.48f, 0.62f, 0.85f);
        public Color borderHover = new Color(0.39f, 0.92f, 0.84f, 1f);
        public Color borderDanger = new Color(0.86f, 0.32f, 0.28f, 0.92f);

        [Header("Text Colors")]
        public Color textPrimary = Color.white;
        public Color textMuted = new Color(0.58f, 0.72f, 0.82f, 1f);
        public Color textAccent = new Color(0.39f, 0.92f, 0.84f, 1f);
        public Color textGold = new Color(0.95f, 0.78f, 0.32f, 1f);

        [Header("Metrics")]
        [Min(1f)] public float borderThickness = 1.5f;
        [Range(1f, 30f)] public float animSpeed = 14f;
    }
}
