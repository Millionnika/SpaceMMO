using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// Единая панель контекстных подсказок взаимодействия и горячих клавиш в стиле EVE-HUD.
    /// Показывает табличку действия (как при стыковке у станции), режим управления и телеметрию высоты/скорости.
    /// </summary>
    internal sealed class ControlHintsHud
    {
        private static readonly Color Plate = new Color32(7, 17, 29, 232);
        private static readonly Color Accent = new Color32(99, 236, 215, 255);
        private static readonly Color SoftText = new Color32(215, 232, 245, 255);

        private readonly RectTransform root;
        private readonly RectTransform actionPrompt;
        private readonly TMP_Text actionText;
        private readonly RectTransform bar;
        private readonly TMP_Text barText;
        private readonly RectTransform telemetry;
        private readonly TMP_Text telemetryText;

        private string lastAction = string.Empty;
        private string lastBar = string.Empty;
        private int lastSpeedDec = -1;
        private int lastAltDec = -999;

        public ControlHintsHud(Transform parent, TMP_FontAsset font)
        {
            var go = new GameObject("Control Hints HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root = go.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 480;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            (actionPrompt, actionText) = CreatePlate("Interaction Prompt", new Vector2(.5f, 0f), new Vector2(0f, 112f), new Vector2(460f, 40f), font, 17);
            actionPrompt.gameObject.SetActive(false);

            (bar, barText) = CreatePlate("Control Bar", new Vector2(.5f, 0f), new Vector2(0f, 20f), new Vector2(920f, 30f), font, 13);
            (telemetry, telemetryText) = CreatePlate("Telemetry", new Vector2(.5f, 1f), new Vector2(0f, -20f), new Vector2(360f, 28f), font, 13);
            EveUi.AddBorder(actionPrompt, EveUi.BorderHover, 1.3f);
            EveUi.AddBorder(bar, EveUi.BorderIdle, 1f);
            EveUi.AddBorder(telemetry, EveUi.BorderIdle, 1f);
            Attach();
        }

        private static (RectTransform, TMP_Text) CreatePlate(string name, Vector2 anchor, Vector2 pos, Vector2 size, TMP_FontAsset font, int fontSize)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(null, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var bg = rect.GetComponent<Image>();
            bg.color = Plate;
            bg.raycastTarget = false;

            var line = new GameObject("Accent", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            line.SetParent(rect, false);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(.5f, 1f);
            line.anchoredPosition = Vector2.zero;
            line.sizeDelta = new Vector2(0f, 2f);
            var lineImg = line.GetComponent<Image>();
            lineImg.color = Accent;
            lineImg.raycastTarget = false;

            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.rectTransform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(10f, 2f);
            text.rectTransform.offsetMax = new Vector2(-10f, -2f);
            text.font = font;
            text.fontSize = fontSize;
            text.color = SoftText;
            text.alignment = TextAlignmentOptions.Center;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return (rect, text);
        }

        public void Attach()
        {
            actionPrompt.SetParent(root, false);
            bar.SetParent(root, false);
            telemetry.SetParent(root, false);
        }

        public void Update(bool visible, string interactionPrompt, bool piloting, bool gunning, bool sight, bool tacticalView,
            float speed, float altitude)
        {
            if (root.gameObject.activeSelf != visible)
                root.gameObject.SetActive(visible);
            if (!visible) return;

            bool showAction = !string.IsNullOrEmpty(interactionPrompt);
            if (actionPrompt.gameObject.activeSelf != showAction)
                actionPrompt.gameObject.SetActive(showAction);
            if (showAction && lastAction != interactionPrompt)
            {
                lastAction = interactionPrompt;
                actionText.text = interactionPrompt;
            }
            if (showAction)
            {
                float pulse = .985f + .015f * Mathf.Sin(Time.unscaledTime * 4f);
                actionPrompt.localScale = Vector3.one * pulse;
            }

            string barMsg;
            if (sight)
                barMsg = "<color=#63ECD7>[ЛКМ]</color> Выстрел   ·   <color=#63ECD7>[Space]</color> Автоогонь   ·   <color=#63ECD7>[Tab]</color> Цель   ·   <color=#63ECD7>[T]</color> Автозахват   ·   <color=#63ECD7>[G]</color> Выход   ·   <color=#63ECD7>[E]</color> Встать";
            else if (gunning)
                barMsg = "<color=#63ECD7>[G]</color> Прицел   ·   <color=#63ECD7>[Space]</color> Автоогонь   ·   <color=#63ECD7>[Tab]</color> Цель   ·   <color=#63ECD7>[T]</color> Автозахват   ·   <color=#63ECD7>[E]</color> Встать";
            else if (piloting && tacticalView)
                barMsg = "<color=#63ECD7>[ЛКМ]</color> Курс / Цель   ·   <color=#63ECD7>[WASD]</color> Тяга/Стрейф   ·   <color=#63ECD7>[Q/C]</color> Высота   ·   <color=#63ECD7>[V]</color> Кабина   ·   <color=#63ECD7>[O / 1-3]</color> Орбита   ·   <color=#63ECD7>[M]</color> Карта   ·   <color=#63ECD7>[E]</color> Встать";
            else if (piloting)
                barMsg = "<color=#63ECD7>[WASD]</color> Тяга/Стрейф   ·   <color=#63ECD7>[Мышь]</color> Курс/Наклон   ·   <color=#63ECD7>[Q/C]</color> Высота   ·   <color=#63ECD7>[X]</color> Выровнять   ·   <color=#63ECD7>[V]</color> Изометрия   ·   <color=#63ECD7>[G]</color> Прицел   ·   <color=#63ECD7>[E]</color> Встать";
            else
                barMsg = "<color=#63ECD7>[WASD]</color> Ходьба   ·   <color=#63ECD7>[Мышь]</color> Обзор   ·   <color=#63ECD7>[E]</color> Сесть за пульт   ·   <color=#63ECD7>[I]</color> Трюм   ·   <color=#63ECD7>[M]</color> Карта   ·   <color=#63ECD7>[Esc]</color> Меню";

            if (lastBar != barMsg)
            {
                lastBar = barMsg;
                barText.text = barMsg;
            }

            bool showTelemetry = piloting || gunning;
            if (telemetry.gameObject.activeSelf != showTelemetry)
                telemetry.gameObject.SetActive(showTelemetry);
            if (!showTelemetry) return;

            int speedDec = Mathf.RoundToInt(speed * 10f);
            int altDec = Mathf.RoundToInt(altitude * 10f);
            if (speedDec != lastSpeedDec || altDec != lastAltDec)
            {
                lastSpeedDec = speedDec;
                lastAltDec = altDec;
                telemetryText.text = $"СКОРОСТЬ  {speed:0.0} км/с   ·   ВЫСОТА  {(altitude >= 0f ? "+" : "")}{altitude:0.0} км";
            }
        }
    }
}
