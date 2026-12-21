using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// Компактный EVE HUD: кнопка [Меню] у миникарты, тонкая строка клавиш внизу и всплывающие подсказки взаимодействия.
    /// Гарантирует читаемость шрифтов и рамок на любых разрешениях экрана.
    /// </summary>
    internal sealed class ControlHintsHud
    {
        private readonly Canvas canvas;
        private readonly RectTransform root;
        private readonly RectTransform actionPrompt;
        private readonly TMP_Text actionText;
        private readonly RectTransform bar;
        private readonly TMP_Text barText;
        private readonly RectTransform menuBtn;
        private readonly Image menuBg;
        private readonly Image[] menuBorders;
        private readonly TMP_Text menuText;
        private readonly RectTransform cargoBtn;
        private readonly Image cargoBg;
        private readonly Image[] cargoBorders;
        private readonly TMP_Text cargoText;
        private readonly Image[] actionBorders, barBorders;
        private readonly Action onMenuClick;
        private readonly Action onCargoClick;

        private string lastAction = string.Empty;
        private string lastBar = string.Empty;
        private float menuHover, cargoHover;
        private float lastScale = -1f;
        private bool topButtonsPositioned;

        public ControlHintsHud(Transform parent, TMP_FontAsset font, Action onMenu, Action onInventory = null)
        {
            onMenuClick = onMenu;
            onCargoClick = onInventory;
            var existingGo = parent.Find("Control Hints HUD")?.gameObject;
            if (existingGo != null && existingGo.transform.Find("Interaction Prompt") != null
                && existingGo.transform.Find("Control Bar") != null && existingGo.transform.Find("Menu Button") != null
                && existingGo.transform.Find("Cargo Button") != null)
            {
                root = existingGo.GetComponent<RectTransform>();
                canvas = existingGo.GetComponent<Canvas>();
                actionPrompt = existingGo.transform.Find("Interaction Prompt") as RectTransform;
                actionText = actionPrompt.GetComponentInChildren<TMP_Text>(true);
                actionBorders = FindBorders(actionPrompt);
                bar = existingGo.transform.Find("Control Bar") as RectTransform;
                barText = bar.GetComponentInChildren<TMP_Text>(true);
                barBorders = FindBorders(bar);
                menuBtn = existingGo.transform.Find("Menu Button") as RectTransform;
                menuBg = menuBtn.GetComponent<Image>();
                menuText = menuBtn.GetComponentInChildren<TMP_Text>(true);
                menuBorders = FindBorders(menuBtn);
                cargoBtn = existingGo.transform.Find("Cargo Button") as RectTransform;
                cargoBg = cargoBtn.GetComponent<Image>();
                cargoText = cargoBtn.GetComponentInChildren<TMP_Text>(true);
                cargoBorders = FindBorders(cargoBtn);
                actionPrompt.gameObject.SetActive(false);
                return;
            }
            if (existingGo != null) UnityEngine.Object.Destroy(existingGo);

            var go = new GameObject("Control Hints HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root = go.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 480;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            (actionPrompt, actionText, actionBorders) = CreatePlate("Interaction Prompt", new Vector2(.5f, 0f), new Vector2(0f, 148f), new Vector2(440f, 34f), font, 15, EveUi.BorderHover);
            actionPrompt.gameObject.SetActive(false);

            (bar, barText, barBorders) = CreatePlate("Control Bar", new Vector2(.5f, 0f), new Vector2(0f, 13f), new Vector2(860f, 22f), font, 11.5f, EveUi.BorderIdle);

            // Кнопки «МЕНЮ» и «МОДУЛИ [I]» справа от миникарты в левом верхнем углу.
            (menuBtn, menuText, menuBorders) = CreatePlate("Menu Button", new Vector2(0f, 1f), new Vector2(214f, -25f), new Vector2(78f, 26f), font, 12.5f, EveUi.BorderIdle);
            menuText.text = "МЕНЮ";
            menuBg = menuBtn.GetComponent<Image>();
            menuBg.color = EveUi.ButtonIdle;
            menuBg.raycastTarget = true;

            (cargoBtn, cargoText, cargoBorders) = CreatePlate("Cargo Button", new Vector2(0f, 1f), new Vector2(308f, -25f), new Vector2(96f, 26f), font, 12f, EveUi.BorderIdle);
            cargoText.text = "МОДУЛИ [I]";
            cargoBg = cargoBtn.GetComponent<Image>();
            cargoBg.color = EveUi.ButtonIdle;
            cargoBg.raycastTarget = true;

            actionPrompt.SetParent(root, false);
            bar.SetParent(root, false);
            menuBtn.SetParent(root, false);
            cargoBtn.SetParent(root, false);
        }

        public bool Contains(Vector2 point) =>
            root != null && root.gameObject.activeInHierarchy &&
            (RectTransformUtility.RectangleContainsScreenPoint(menuBtn, point) ||
             (cargoBtn != null && RectTransformUtility.RectangleContainsScreenPoint(cargoBtn, point)));

        private static Image[] FindBorders(RectTransform rect)
        {
            var list = new System.Collections.Generic.List<Image>(4);
            for (int i = 0; i < rect.childCount; i++)
                if (rect.GetChild(i).name == "Border" && rect.GetChild(i).TryGetComponent<Image>(out var img))
                    list.Add(img);
            return list.Count == 4 ? list.ToArray() : EveUi.AddBorder(rect, EveUi.BorderIdle, 2f);
        }

        private static (RectTransform, TMP_Text, Image[]) CreatePlate(string name, Vector2 anchor, Vector2 pos, Vector2 size,
            TMP_FontAsset font, float fontSize, Color borderColor)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var bg = rect.GetComponent<Image>();
            bg.color = EveUi.PanelBg;
            bg.raycastTarget = false;

            var borders = EveUi.AddBorder(rect, borderColor, 2f);

            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.rectTransform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8f, 2f);
            text.rectTransform.offsetMax = new Vector2(-8f, -2f);
            text.font = font;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = 9f;
            text.color = new Color(.88f, .94f, .98f);
            text.alignment = TextAlignmentOptions.Center;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return (rect, text, borders);
        }

        private void EnsureCrispBorders()
        {
            float scale = Mathf.Max(canvas.scaleFactor, .25f);
            if (Mathf.Approximately(scale, lastScale)) return;
            lastScale = scale;
            float t = Mathf.Max(2f, 1.8f / scale);
            void Apply(Image[] b)
            {
                if (b == null || b.Length < 4) return;
                b[0].rectTransform.sizeDelta = new Vector2(0f, t);
                b[1].rectTransform.sizeDelta = new Vector2(0f, t);
                b[2].rectTransform.sizeDelta = new Vector2(t, 0f);
                b[3].rectTransform.sizeDelta = new Vector2(t, 0f);
            }
            Apply(actionBorders);
            Apply(barBorders);
            Apply(menuBorders);
            Apply(cargoBorders);
        }

        public void Update(bool visible, string interactionPrompt, bool piloting, bool gunning, bool sight, bool tacticalView, bool minimapVisible = true)
        {
            if (root.gameObject.activeSelf != visible)
                root.gameObject.SetActive(visible);
            if (!visible) return;

            EnsureCrispBorders();

            Vector2 menuTarget = minimapVisible ? new Vector2(214f, -25f) : new Vector2(51f, -25f);
            Vector2 cargoTarget = minimapVisible ? new Vector2(308f, -25f) : new Vector2(144f, -25f);
            if (!topButtonsPositioned)
            {
                topButtonsPositioned = true;
                menuBtn.anchoredPosition = menuTarget;
                if (cargoBtn != null) cargoBtn.anchoredPosition = cargoTarget;
            }
            else
            {
                float k = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
                menuBtn.anchoredPosition = Vector2.Lerp(menuBtn.anchoredPosition, menuTarget, k);
                if (cargoBtn != null) cargoBtn.anchoredPosition = Vector2.Lerp(cargoBtn.anchoredPosition, cargoTarget, k);
            }

            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState != CursorLockMode.Locked)
            {
                Vector2 ptr = mouse.position.ReadValue();
                bool over = RectTransformUtility.RectangleContainsScreenPoint(menuBtn, ptr);
                EveUi.AnimateButton(menuBtn, menuBg, menuBorders, menuText, over, mouse.leftButton.isPressed, true, false, ref menuHover);
                if (over && mouse.leftButton.wasPressedThisFrame)
                    onMenuClick?.Invoke();

                if (cargoBtn != null)
                {
                    bool overCargo = RectTransformUtility.RectangleContainsScreenPoint(cargoBtn, ptr);
                    EveUi.AnimateButton(cargoBtn, cargoBg, cargoBorders, cargoText, overCargo, mouse.leftButton.isPressed, true, false, ref cargoHover);
                    if (overCargo && mouse.leftButton.wasPressedThisFrame)
                        onCargoClick?.Invoke();
                }
            }

            bool showAction = !string.IsNullOrEmpty(interactionPrompt);
            if (actionPrompt.gameObject.activeSelf != showAction)
                actionPrompt.gameObject.SetActive(showAction);
            if (showAction)
            {
                if (lastAction != interactionPrompt)
                {
                    lastAction = interactionPrompt;
                    actionText.text = interactionPrompt;
                }
                float pulse = .988f + .012f * Mathf.Sin(Time.unscaledTime * 4f);
                actionPrompt.localScale = Vector3.one * pulse;
            }

            string barMsg;
            if (sight)
                barMsg = "<color=#63ECD7>[ЛКМ]</color> Выстрел  ·  <color=#63ECD7>[Space]</color> Авто  ·  <color=#63ECD7>[Tab]</color> Цель  ·  <color=#63ECD7>[Alt]</color> Курсор  ·  <color=#63ECD7>[I]</color> Модули  ·  <color=#63ECD7>[G]</color> Выход";
            else if (gunning)
                barMsg = "<color=#63ECD7>[G]</color> Прицел  ·  <color=#63ECD7>[Space]</color> Авто  ·  <color=#63ECD7>[Tab]</color> Цель  ·  <color=#63ECD7>[I]</color> Модули  ·  <color=#63ECD7>[E]</color> Встать";
            else if (piloting && tacticalView)
                barMsg = "<color=#63ECD7>[ЛКМ]</color> Курс/Цель  ·  <color=#63ECD7>[Колесо]</color> Зум  ·  <color=#63ECD7>[WASD]</color> Тяга  ·  <color=#63ECD7>[V]</color> Кабина  ·  <color=#63ECD7>[O/1-3]</color> Орбита  ·  <color=#63ECD7>[I]</color> Модули";
            else if (piloting)
                barMsg = "<color=#63ECD7>[WASD]</color> Тяга  ·  <color=#63ECD7>[Мышь]</color> Курс  ·  <color=#63ECD7>[Alt]</color> Курсор  ·  <color=#63ECD7>[V]</color> Изометрия  ·  <color=#63ECD7>[G]</color> Прицел  ·  <color=#63ECD7>[I]</color> Модули";
            else
                barMsg = "<color=#63ECD7>[WASD]</color> Ходьба  ·  <color=#63ECD7>[Мышь]</color> Обзор  ·  <color=#63ECD7>[Alt]</color> Курсор  ·  <color=#63ECD7>[E]</color> Занять пульт  ·  <color=#63ECD7>[I]</color> Трюм/Модули  ·  <color=#63ECD7>[M]</color> Карта";

            if (lastBar != barMsg)
            {
                lastBar = barMsg;
                barText.text = barMsg;
            }
        }
    }
}
