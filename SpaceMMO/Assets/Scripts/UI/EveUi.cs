using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// Общие примитивы и плавные анимации интерфейса в стиле EVE Online:
    /// тёмные полупрозрачные панели с тонкой бирюзовой рамкой, заголовками и анимацией наведения.
    /// </summary>
    public static class EveUi
    {
        public static readonly Color Backdrop = new Color32(3, 8, 16, 205);
        public static readonly Color PanelBg = new Color32(8, 19, 30, 238);
        public static readonly Color SubPanelBg = new Color32(11, 25, 39, 240);
        public static readonly Color HeaderBg = new Color32(22, 68, 98, 255);
        public static readonly Color SubHeaderBg = new Color32(24, 52, 76, 255);
        public static readonly Color BorderIdle = new Color32(44, 111, 158, 210);
        public static readonly Color BorderHover = new Color32(99, 236, 215, 255);
        public static readonly Color BorderDanger = new Color32(190, 68, 60, 230);
        public static readonly Color ButtonIdle = new Color32(15, 34, 50, 245);
        public static readonly Color ButtonHover = new Color32(25, 76, 102, 255);
        public static readonly Color ButtonDanger = new Color32(52, 16, 18, 245);
        public static readonly Color ButtonDangerHover = new Color32(96, 26, 30, 255);
        public static readonly Color ButtonDisabled = new Color32(12, 22, 33, 210);
        public static readonly Color Accent = new Color32(99, 236, 215, 255);
        public static readonly Color Gold = new Color32(255, 206, 113, 255);
        public static readonly Color Muted = new Color32(154, 184, 206, 255);

        private static Sprite solidSprite;

        /// <summary>Белый 1x1-спрайт: нужен для Image.Type.Filled (без спрайта Unity игнорирует fillAmount).</summary>
        public static Sprite SolidSprite => solidSprite != null ? solidSprite : solidSprite = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
            new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);

        public static RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static Image Box(Transform parent, string name, Vector2 pos, Vector2 size, Color color, bool raycast = false)
        {
            var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image[] AddBorder(RectTransform target, Color color, float thickness = 1.5f)
        {
            var borders = new Image[4];
            borders[0] = Edge(target, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, thickness), color);
            borders[1] = Edge(target, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, thickness), color);
            borders[2] = Edge(target, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(thickness, 0f), color);
            borders[3] = Edge(target, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(thickness, 0f), color);
            return borders;
        }

        private static Image Edge(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 size, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var r = img.rectTransform;
            r.SetParent(parent, false);
            r.anchorMin = aMin;
            r.anchorMax = aMax;
            r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = size;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TMP_Text Text(Transform parent, TMP_FontAsset font, string value, Vector2 pos, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = Rect(parent, "Label", pos, size).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = value;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        public static void AnimateButton(RectTransform rect, Image bg, Image[] borders, TMP_Text label,
            bool hovered, bool pressed, bool enabled, bool danger, ref float hoverT)
        {
            float target = enabled && hovered ? 1f : 0f;
            float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            hoverT = Mathf.Lerp(hoverT, target, k);

            Color idleBg = !enabled ? ButtonDisabled : danger ? ButtonDanger : ButtonIdle;
            Color activeBg = danger ? ButtonDangerHover : ButtonHover;
            bg.color = Color.Lerp(idleBg, activeBg, hoverT);

            Color idleBorder = !enabled ? new Color(BorderIdle.r, BorderIdle.g, BorderIdle.b, .35f) : danger ? BorderDanger : BorderIdle;
            Color activeBorder = danger ? new Color(1f, .45f, .4f, 1f) : BorderHover;
            Color borderColor = Color.Lerp(idleBorder, activeBorder, hoverT);
            if (borders != null)
                for (int i = 0; i < borders.Length; i++)
                    if (borders[i]) borders[i].color = borderColor;

            if (label)
                label.color = !enabled ? Muted : Color.Lerp(new Color(.88f, .94f, .98f), Color.white, hoverT);

            float scale = !enabled ? 1f : pressed && hovered ? .985f : 1f + hoverT * .022f;
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * scale, k);
        }
    }
}
