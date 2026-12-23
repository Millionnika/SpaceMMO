using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class ServerFields
    {
        private readonly TMP_InputField ip, port;
        private readonly PrototypeNetwork network;
        private string error;

        public ServerFields(Transform parent, TMP_FontAsset font, PrototypeNetwork network, float y)
        {
            this.network = network;
            ip = Create(parent, font, y, "IPv4 сервера", -39, 166, network.ServerAddress, 15);
            port = Create(parent, font, y, "Порт", 87, 72, network.ServerPort.ToString(), 5);
            port.characterValidation = TMP_InputField.CharacterValidation.Digit;

            ip.onValueChanged.AddListener(_ => error = null);
            port.onValueChanged.AddListener(_ => error = null);
        }

        public static TMP_InputField Create(Transform parent, TMP_FontAsset font, float y, string title, float x, float width, string initial, int limit)
        {
            EveUi.Text(parent, font, title, new Vector2(x, y + 24), new Vector2(width, 18),
                12, EveUi.Accent, TextAlignmentOptions.Left);
            var box = EveUi.Box(parent, title, new Vector2(x, y), new Vector2(width, 30), EveUi.ButtonIdle, true);
            EveUi.AddBorder(box.rectTransform, EveUi.BorderIdle, 1);
            var area = EveUi.Rect(box.transform, "Viewport", Vector2.zero, new Vector2(width - 10, 26));
            area.gameObject.AddComponent<RectMask2D>();
            var text = (TextMeshProUGUI)EveUi.Text(area, font, "", Vector2.zero, area.sizeDelta,
                15, Color.white, TextAlignmentOptions.Left);
            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = box;
            input.textViewport = area;
            input.textComponent = text;
            input.characterLimit = limit;
            input.text = initial;

            return input;
        }
        public string Status(string status) => error ?? status;

        public void SetEnabled(bool enabled)
        {
            ip.interactable = port.interactable = enabled;
        }

        public void Start(Action connect, bool host = false)
        {
            error = network.ConfigureEndpoint(ip.text.Trim(), port.text.Trim(), host);
            if (error == null) connect();
        }
    }
}
