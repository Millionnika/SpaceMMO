using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceMMO
{
    public enum HudButtonVariant : byte { Standard, Accent, Danger, Slot }

    /// <summary>
    /// Компонент-конструктор анимированной кнопки меню или HUD на сцене.
    /// Полностью редактируется в Scene View / Inspector и автоматически анимируется в Play Mode.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform), typeof(Image))]
    public sealed class HudButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public HudThemeConfig theme;
        public string labelText = "КНОПКА";
        public HudButtonVariant variant = HudButtonVariant.Standard;
        public float fontSize = 13.5f;
        public float borderThickness = 1.4f;
        [Range(1f, 1.12f)] public float hoverScale = 1.035f;
        public bool activeState;

        [SerializeField, HideInInspector] private Image background;
        [SerializeField, HideInInspector] private TMP_Text label;
        [SerializeField, HideInInspector] private Image[] borders;

        private bool hovered;
        private bool pressed;
        private float hoverT;

        public event Action Clicked;

        public void SetText(string text)
        {
            labelText = text;
            if (label != null && label.text != text) label.text = text;
        }

        public void SetClickHandler(Action handler)
        {
            Clicked = handler;
        }

        private void OnEnable()
        {
            hovered = false;
            pressed = false;
            hoverT = 0f;
            ApplyStyle();
        }

        private void OnValidate() { if (!Application.isPlaying) ApplyStyle(); }

        [ContextMenu("Применить стиль кнопки")]
        public void ApplyStyle()
        {
            background ??= GetComponent<Image>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                var lgo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lgo.transform.SetParent(transform, false);
                label = lgo.GetComponent<TMP_Text>();
                var lrt = label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(8f, 2f);
                lrt.offsetMax = new Vector2(-8f, -2f);
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
            }
            if (theme != null && theme.font != null) label.font = theme.font;
            label.text = labelText;
            label.enableAutoSizing = true;
            label.fontSizeMax = Mathf.Max(9f, fontSize);
            label.fontSizeMin = 8f;

            EnsureBorders((RectTransform)transform);
            RefreshVisual(0f);
        }

        private void EnsureBorders(RectTransform rt)
        {
            if (borders == null || borders.Length != 4 || borders[0] == null)
            {
                var found = new Image[4];
                int idx = 0;
                for (int i = 0; i < transform.childCount && idx < 4; i++)
                    if (transform.GetChild(i).name == "Border" && transform.GetChild(i).TryGetComponent<Image>(out var img))
                        found[idx++] = img;
                borders = idx == 4 ? found : EveUi.AddBorder(rt, EveUi.BorderIdle, borderThickness);
            }
            float t = Mathf.Max(1f, borderThickness);
            if (borders == null || borders.Length < 4) return;
            for (int i = 0; i < 4; i++)
            {
                if (borders[i] == null) continue;
                var brt = borders[i].rectTransform;
                if (i < 2) brt.sizeDelta = new Vector2(0f, t);
                else brt.sizeDelta = new Vector2(t, 0f);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float speed = theme != null ? theme.animSpeed : 14f;
            float target = hovered ? 1f : 0f;
            if (!Mathf.Approximately(hoverT, target))
            {
                hoverT = Mathf.Lerp(hoverT, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
                if (Mathf.Abs(hoverT - target) < 0.002f) hoverT = target;
            }
            RefreshVisual(hoverT);
        }

        private void RefreshVisual(float t)
        {
            if (background == null) return;
            bool danger = variant == HudButtonVariant.Danger;
            Color idle = danger ? (theme ? theme.dangerIdle : EveUi.ButtonDanger)
                : activeState ? (theme ? theme.buttonActive : EveUi.ButtonHover)
                : (theme ? theme.buttonIdle : EveUi.ButtonIdle);
            Color hov = danger ? (theme ? theme.dangerHover : EveUi.ButtonDangerHover)
                : (theme ? theme.buttonHover : EveUi.ButtonHover);
            if (pressed) hov = Color.Lerp(hov, Color.white, 0.14f);
            background.color = Color.Lerp(idle, hov, t);

            Color bIdle = danger ? (theme ? theme.borderDanger : EveUi.BorderDanger)
                : activeState ? (theme ? theme.borderHover : EveUi.BorderHover)
                : (theme ? theme.borderIdle : EveUi.BorderIdle);
            Color bHov = danger ? new Color(1f, 0.48f, 0.42f, 1f) : (theme ? theme.borderHover : EveUi.BorderHover);
            Color bCol = Color.Lerp(bIdle, bHov, t);
            if (borders != null)
                for (int i = 0; i < borders.Length; i++)
                    if (borders[i] != null) borders[i].color = bCol;

            if (label != null)
            {
                Color accent = variant == HudButtonVariant.Accent ? (theme ? theme.textAccent : EveUi.Accent) : Color.white;
                label.color = Color.Lerp(accent, Color.white, t);
            }

            if (Application.isPlaying)
            {
                float scale = pressed ? 0.97f : 1f + t * (hoverScale - 1f);
                transform.localScale = Vector3.one * scale;
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) pressed = true; }
        public void OnPointerUp(PointerEventData eventData) => pressed = false;
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke();
        }
    }
}
