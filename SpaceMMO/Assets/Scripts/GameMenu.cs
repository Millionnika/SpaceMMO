using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class GameMenu
    {
        private readonly GameObject root, main, multiplayer;
        private readonly TMP_Text status;
        private readonly MenuRow[] mainRows, multiplayerRows;
        private static readonly Color RowColor = new Color32(23, 45, 65, 255);
        private static readonly Color HoverColor = new Color32(35, 83, 106, 255);
        private static readonly Color DisabledColor = new Color32(18, 30, 44, 255);

        public bool Open => root.activeSelf;

        public GameMenu(Transform parent, TMP_FontAsset font, Action host, Action join, Action crew, Action disconnect, Action quit)
        {
            root = new GameObject("Game menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = new Color(0f, .025f, .055f, .76f);

            var panel = Rect(root.transform, "Panel", Vector2.zero, new Vector2(374, 342));
            panel.gameObject.AddComponent<Image>().color = new Color32(10, 21, 33, 255);
            Rect(panel, "Accent", new Vector2(0, 169), new Vector2(374, 4))
                .gameObject.AddComponent<Image>().color = new Color32(86, 228, 223, 255);

            main = Rect(panel, "Main page", Vector2.zero, panel.sizeDelta).gameObject;
            multiplayer = Rect(panel, "Multiplayer page", Vector2.zero, panel.sizeDelta).gameObject;
            Label(main.transform, font, "Меню игры", 119, 26);
            Label(main.transform, font, "Esc — вернуться в игру", -127, 15);
            Label(multiplayer.transform, font, "Мультиплеер", 119, 26);
            status = Label(multiplayer.transform, font, "", 83, 15);
            mainRows = new[]
            {
                new MenuRow(main.transform, font, "Мультиплеер", 39, () => SelectPage(true)),
                new MenuRow(main.transform, font, "Выйти из игры", -17, quit)
            };
            multiplayerRows = new[]
            {
                new MenuRow(multiplayer.transform, font, "Запустить хостинг", 45, host),
                new MenuRow(multiplayer.transform, font, "Войти на своём корабле", 4, join),
                new MenuRow(multiplayer.transform, font, "Войти в экипаж", -37, crew),
                new MenuRow(multiplayer.transform, font, "Отключиться", -78, disconnect),
                new MenuRow(multiplayer.transform, font, "Назад", -119, () => SelectPage(false))
            };
            root.SetActive(false);
        }

        public void Show()
        {
            SelectPage(false);
            root.SetActive(true);
        }

        public void Hide() => root.SetActive(false);

        public bool Back()
        {
            if (!multiplayer.activeSelf) return false;
            SelectPage(false);
            return true;
        }

        private void SelectPage(bool showMultiplayer)
        {
            main.SetActive(!showMultiplayer);
            multiplayer.SetActive(showMultiplayer);
        }

        public void Update(string networkStatus, bool sessionActive, Vector2 pointer, bool clicked)
        {
            if (multiplayer.activeSelf)
            {
                if (status.text != networkStatus) status.text = networkStatus;
                multiplayerRows[0].Enabled = !sessionActive;
                multiplayerRows[1].Enabled = !sessionActive;
                multiplayerRows[2].Enabled = !sessionActive;
                multiplayerRows[3].Enabled = sessionActive;
            }
            var rows = multiplayer.activeSelf ? multiplayerRows : mainRows;
            foreach (var row in rows)
            {
                bool hovered = row.Enabled && RectTransformUtility.RectangleContainsScreenPoint(row.Rect, pointer);
                row.Background.color = hovered ? HoverColor : row.Enabled ? RowColor : DisabledColor;
                row.Label.color = row.Enabled ? Color.white : new Color32(127, 146, 162, 255);
                if (clicked && hovered)
                {
                    row.Action();
                    return;
                }
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TMP_Text Label(Transform parent, TMP_FontAsset font, string text, float y, float size)
        {
            var label = Rect(parent, "Label", new Vector2(0, y), new Vector2(320, 38))
                .gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private sealed class MenuRow
        {
            public readonly RectTransform Rect;
            public readonly Image Background;
            public readonly TMP_Text Label;
            public readonly Action Action;
            public bool Enabled = true;

            public MenuRow(Transform parent, TMP_FontAsset font, string title, float y, Action action)
            {
                Rect = GameMenu.Rect(parent, title, new Vector2(0, y), new Vector2(300, 41));
                Background = Rect.gameObject.AddComponent<Image>();
                Background.color = RowColor;
                Label = GameMenu.Label(Rect, font, title, 0, 17);
                Label.rectTransform.sizeDelta = new Vector2(286, 38);
                Action = action;
            }
        }
    }
}
