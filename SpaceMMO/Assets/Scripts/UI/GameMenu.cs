using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class GameMenu
    {
        private enum Page { Main, Multiplayer, Settings }

        private readonly ServerFields serverFields;
        private readonly GameObject root, main, multiplayer, settings;
        private readonly RectTransform panel;
        private readonly CanvasGroup panelGroup;
        private readonly TMP_Text status, shipSummary, vsyncValue, fpsValue;
        private readonly MenuRow[] mainRows, multiplayerRows, settingsRows;
        private Page page;
        private float openAnim;

        public bool Open => root.activeSelf;

        public GameMenu(Transform parent, TMP_FontAsset font, Action resume, Action openInventory, Action host, Action join, Action crew, Action disconnect, Action toMainMenu, Action quit, PrototypeNetwork network)
        {
            var existing = parent.Find("Game menu")?.gameObject;
            if (existing != null) UnityEngine.Object.Destroy(existing);
            root = new GameObject("Game menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = EveUi.Backdrop;

            panel = EveUi.Rect(root.transform, "Panel", Vector2.zero, new Vector2(780, 470));
            panel.gameObject.AddComponent<Image>().color = EveUi.PanelBg;
            panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            EveUi.AddBorder(panel, EveUi.BorderIdle, 1.5f);

            // Заголовок в стиле EVE Pause
            EveUi.Box(panel, "Header", new Vector2(0, 203), new Vector2(780, 64), EveUi.HeaderBg);
            EveUi.Text(panel, font, "ПАУЗА", new Vector2(0, 213), new Vector2(500, 32), 25, Color.white);
            EveUi.Text(panel, font, "SpaceMMO  ·  Esc — вернуться в полёт", new Vector2(0, 187), new Vector2(500, 22), 13, EveUi.Muted);

            // Правая информационная колонка (Корабль и управление, как на референсе)
            var infoBox = EveUi.Box(panel, "Info Box", new Vector2(146, -34), new Vector2(452, 374), EveUi.SubPanelBg).rectTransform;
            EveUi.AddBorder(infoBox, EveUi.BorderIdle, 1f);
            EveUi.Box(infoBox, "Info Header", new Vector2(0, 173), new Vector2(452, 28), EveUi.SubHeaderBg);
            EveUi.Text(infoBox, font, "УПРАВЛЕНИЕ И СИСТЕМЫ", new Vector2(12, 173), new Vector2(420, 24), 13, Color.white, TextAlignmentOptions.Left);
            shipSummary = EveUi.Text(infoBox, font, "", new Vector2(0, 118), new Vector2(416, 62), 16, EveUi.Gold, TextAlignmentOptions.TopLeft);
            EveUi.Text(infoBox, font,
                "<color=#63ECD7>WASD</color>  — тяга и стрейф / ходьба по мостику\n" +
                "<color=#63ECD7>Мышь / ЛКМ</color>  — курс (изометрия) или поворот (кабина)\n" +
                "<color=#63ECD7>Q / C</color>  — подъём и снижение в коридоре ±250 м\n" +
                "<color=#63ECD7>X</color>  — выровнять нос в горизонт\n" +
                "<color=#63ECD7>E</color>  — сесть за пульт / встать с кресла\n" +
                "<color=#63ECD7>V</color>  — переключить кабина / изометрия\n" +
                "<color=#63ECD7>G / Space</color>  — прицел орудий / залп\n" +
                "<color=#63ECD7>B / I / M</color>  — док / трюм / карта сектора",
                new Vector2(0, -38), new Vector2(416, 232), 14, new Color(.84f, .91f, .96f), TextAlignmentOptions.TopLeft);

            // Левая колонка меню
            var leftBox = EveUi.Box(panel, "Menu Box", new Vector2(-232, -34), new Vector2(280, 374), EveUi.SubPanelBg).rectTransform;
            EveUi.AddBorder(leftBox, EveUi.BorderIdle, 1f);
            EveUi.Box(leftBox, "Menu Header", new Vector2(0, 173), new Vector2(280, 28), EveUi.SubHeaderBg);
            EveUi.Text(leftBox, font, "МЕНЮ", new Vector2(12, 173), new Vector2(250, 24), 13, Color.white, TextAlignmentOptions.Left);

            main = EveUi.Rect(leftBox, "Main page", Vector2.zero, leftBox.sizeDelta).gameObject;
            multiplayer = EveUi.Rect(leftBox, "Multiplayer page", Vector2.zero, leftBox.sizeDelta).gameObject;
            settings = EveUi.Rect(leftBox, "Settings page", Vector2.zero, leftBox.sizeDelta).gameObject;

            mainRows = new[]
            {
                new MenuRow(main.transform, font, "ПРОДОЛЖИТЬ", 132, () => (resume ?? Hide)()),
                new MenuRow(main.transform, font, "ИНВЕНТАРЬ И МОДУЛИ", 82, () => { Hide(); openInventory?.Invoke(); }),
                new MenuRow(main.transform, font, "НАСТРОЙКИ", 32, () => SelectPage(Page.Settings)),
                new MenuRow(main.transform, font, "МУЛЬТИПЛЕЕР", -18, () => SelectPage(Page.Multiplayer)),
                new MenuRow(main.transform, font, "В ГЛАВНОЕ МЕНЮ", -84, () => { Hide(); toMainMenu?.Invoke(); }),
                new MenuRow(main.transform, font, "ВЫХОД", -138, quit, danger: true)
            };

            serverFields = new ServerFields(multiplayer.transform, font, network, 91);
            status = EveUi.Text(multiplayer.transform, font, "", new Vector2(0, 143), new Vector2(250, 24), 13, EveUi.Accent);
            multiplayerRows = new[]
            {
                new MenuRow(multiplayer.transform, font, "ЗАПУСТИТЬ ХОСТ", 46, () => serverFields.Start(host, true)),
                new MenuRow(multiplayer.transform, font, "ВОЙТИ (СВОЙ КОРАБЛЬ)", 0, () => serverFields.Start(join)),
                new MenuRow(multiplayer.transform, font, "ВОЙТИ В ЭКИПАЖ", -46, () => serverFields.Start(crew)),
                new MenuRow(multiplayer.transform, font, "ОТКЛЮЧИТЬСЯ", -92, disconnect),
                new MenuRow(multiplayer.transform, font, "НАЗАД", -140, () => SelectPage(Page.Main))
            };

            vsyncValue = EveUi.Text(settings.transform, font, "", new Vector2(0, 118), new Vector2(246, 22), 13, EveUi.Accent);
            fpsValue = EveUi.Text(settings.transform, font, "", new Vector2(0, 34), new Vector2(246, 22), 13, EveUi.Accent);
            settingsRows = new[]
            {
                new MenuRow(settings.transform, font, "ВЕРТ. СИНХР. (VSYNC)", 84, () => { GameSettings.SetVSync(!GameSettings.VSync); RefreshSettingsLabels(); }),
                new MenuRow(settings.transform, font, "ЛИМИТ FPS", 0, () => { GameSettings.CycleFps(); RefreshSettingsLabels(); }),
                new MenuRow(settings.transform, font, "НАЗАД", -140, () => SelectPage(Page.Main))
            };
            RefreshSettingsLabels();
            root.SetActive(false);
        }

        private void RefreshSettingsLabels()
        {
            vsyncValue.text = "VSync: " + (GameSettings.VSync ? "Вкл (частота монитора)" : "Выкл");
            fpsValue.text = GameSettings.VSync ? "Лимит FPS: управляется VSync" : "Лимит FPS: " + GameSettings.FpsLabel();
        }

        public void Show(string hullName = null, float speed = 0f, float altitude = 0f)
        {
            shipSummary.text = string.IsNullOrEmpty(hullName)
                ? "Режим сектора\nНажмите Esc, чтобы продолжить полёт."
                : $"Корабль: {hullName}\nСкорость: {speed * SpaceUnits.Metres:0.#} м/с   ·   Высота: {(altitude >= 0f ? "+" : "")}{SpaceUnits.Distance(altitude)}";
            SelectPage(Page.Main);
            RefreshSettingsLabels();
            openAnim = 0f;
            panelGroup.alpha = 0f;
            panel.localScale = Vector3.one * .95f;
            root.SetActive(true);
        }

        public void ShowNetwork() => SelectPage(Page.Multiplayer);

        public void Hide() => root.SetActive(false);

        public bool Back()
        {
            if (page == Page.Main) return false;
            SelectPage(Page.Main);
            return true;
        }

        private void SelectPage(Page next)
        {
            page = next;
            main.SetActive(next == Page.Main);
            multiplayer.SetActive(next == Page.Multiplayer);
            settings.SetActive(next == Page.Settings);
        }

        public void Update(string networkStatus, bool sessionActive, Vector2 pointer, bool clicked)
        {
            openAnim = Mathf.Min(1f, openAnim + Time.unscaledDeltaTime * 7f);
            float ease = 1f - Mathf.Pow(1f - openAnim, 3f);
            panelGroup.alpha = ease;
            panel.localScale = Vector3.one * Mathf.Lerp(.95f, 1f, ease);

            if (page == Page.Multiplayer)
            {
                serverFields.SetEnabled(!sessionActive);
                networkStatus = serverFields.Status(networkStatus);
                if (status.text != networkStatus) status.text = networkStatus;
                multiplayerRows[0].Enabled = !sessionActive;
                multiplayerRows[1].Enabled = !sessionActive;
                multiplayerRows[2].Enabled = !sessionActive;
                multiplayerRows[3].Enabled = sessionActive;
            }

            bool pressed = Mouse.current?.leftButton.isPressed == true;
            var rows = page == Page.Multiplayer ? multiplayerRows : page == Page.Settings ? settingsRows : mainRows;
            foreach (var row in rows)
            {
                bool hovered = row.Enabled && RectTransformUtility.RectangleContainsScreenPoint(row.Rect, pointer);
                EveUi.AnimateButton(row.Rect, row.Background, row.Borders, row.Label, hovered, pressed, row.Enabled, row.Danger, ref row.HoverT);
                if (clicked && hovered)
                {
                    row.Action();
                    return;
                }
            }
        }

        private sealed class MenuRow
        {
            public readonly RectTransform Rect;
            public readonly Image Background;
            public readonly Image[] Borders;
            public readonly TMP_Text Label;
            public readonly Action Action;
            public readonly bool Danger;
            public bool Enabled = true;
            public float HoverT;

            public MenuRow(Transform parent, TMP_FontAsset font, string title, float y, Action action, bool danger = false)
            {
                Danger = danger;
                Rect = EveUi.Rect(parent, title, new Vector2(0, y), new Vector2(246, 42));
                Background = Rect.gameObject.AddComponent<Image>();
                Background.color = danger ? EveUi.ButtonDanger : EveUi.ButtonIdle;
                Borders = EveUi.AddBorder(Rect, danger ? EveUi.BorderDanger : EveUi.BorderIdle, 1.2f);
                Label = EveUi.Text(Rect, font, title, Vector2.zero, new Vector2(230, 36), 14, Color.white);
                Action = action;
            }
        }
    }
}
