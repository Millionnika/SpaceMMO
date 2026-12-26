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
        private readonly bool localMode;
        private string error;
        public string LoginKey => "SpaceMMO/" + ip.text.Trim().ToLowerInvariant() + ":" + port.text;
        public event Action EndpointChanged;

        public ServerFields(Transform parent, TMP_FontAsset font, PrototypeNetwork network, float y, bool localMode = false)
        {
            this.network = network;
            this.localMode = localMode;
            string initialAddress = localMode ? PlayerPrefs.GetString("SpaceMMO.LocalAddress", "127.0.0.1") : network.ServerAddress;
            string initialPort = localMode ? PlayerPrefs.GetString("SpaceMMO.LocalPort", "7777") : PlayerPrefs.GetString("SpaceMMO.OnlinePort", network.ServerPort.ToString());
            ip = Create(parent, font, y, "IP или имя сервера", -39, 166, initialAddress, 253);
            port = Create(parent, font, y, "Порт", 87, 72, initialPort, 5);
            port.characterValidation = TMP_InputField.CharacterValidation.Digit;

            ip.onValueChanged.AddListener(_ => { error = null; EndpointChanged?.Invoke(); });
            port.onValueChanged.AddListener(_ => { error = null; EndpointChanged?.Invoke(); });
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

        private bool resolving;

        public async void Start(Action connect, bool host = false)
        {
            if (await Prepare(host)) connect();
        }

        public async System.Threading.Tasks.Task<bool> CheckStatus()
        {
            if (!await Prepare(false, true)) return false;
            return await PilotService.IsOnline(ushort.Parse(port.text));
        }

        private async System.Threading.Tasks.Task<bool> Prepare(bool host, bool probe = false)
        {
            if (resolving) return false;
            string address = ip.text.Trim();
#if UNITY_EDITOR_WIN
            // The editor can reach its own server directly even when a VPN routes the public IP.
            if (!host && address.Contains("#"))
            {
                var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SpaceMMO", "Dev70");
                var invite = System.IO.Path.Combine(folder, "invite.txt");
                var endpoint = System.IO.Path.Combine(folder, "endpoint.txt");
                try
                {
                    if (System.IO.File.Exists(invite) && System.IO.File.Exists(endpoint) &&
                        string.Equals(address, System.IO.File.ReadAllText(invite).Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        string local = System.IO.File.ReadAllText(endpoint).Trim();
                        if (local.EndsWith(address.Substring(address.IndexOf('#')), StringComparison.OrdinalIgnoreCase))
                            address = local;
                    }
                }
                catch (System.IO.IOException) { /* Use the entered address while the launcher updates its files. */ }
                catch (UnauthorizedAccessException) { /* The local launcher belongs to another user. */ }
            }
#endif
            int marker = address.IndexOf('#');
            string pin = marker < 0 ? null : address.Substring(marker + 1);
            if (pin != null && (pin.Length != 64 || !System.Text.RegularExpressions.Regex.IsMatch(pin, "^[0-9a-fA-F]+$")))
            {
                error = "Вставьте адрес целиком";
                return false;
            }
            if (marker >= 0) address = address.Substring(0, marker);
            string resolved = address;
            bool tailnet = !host && address.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase)
                && Uri.CheckHostName(address) == UriHostNameType.Dns;
            if (tailnet)
            {
                resolving = true;
                error = "Поиск сервера…";
                try
                {
                    var addresses = await System.Net.Dns.GetHostAddressesAsync(address);
                    if (!ip || !ip.isActiveAndEnabled || ip.text.Trim().Split('#')[0] != address) return false;
                    resolved = Array.Find(addresses, IsTailnetAddress)?.ToString();
                }
                catch (System.Net.Sockets.SocketException) { resolved = null; }
                finally { resolving = false; }
                if (resolved == null)
                {
                    error = "Проверьте Tailscale и имя сервера";
                    return false;
                }
            }
            string previousAddress = localMode ? network.ServerAddress : null;
            string previousPort = localMode ? network.ServerPort.ToString() : null;
            if (probe && pin == null && !tailnet && !address.StartsWith("127.", StringComparison.Ordinal))
            {
                error = "Вставьте полный код сервера";
                return false;
            }
            error = GameTransport.ConfigureEndpoint(resolved, port.text.Trim(), host, !probe);
            if (error != null) return false;
            PilotService.Configure(tailnet || pin != null ? $"https://{address}:8443" : null, pin);
            if (probe) return true;
            if (localMode)
            {
                PlayerPrefs.SetString("SpaceMMO.ServerName", previousAddress);
                if (!PlayerPrefs.HasKey("SpaceMMO.OnlinePort"))
                    PlayerPrefs.SetString("SpaceMMO.OnlinePort", previousPort);
                PlayerPrefs.SetString("SpaceMMO.LocalAddress", ip.text.Trim());
                PlayerPrefs.SetString("SpaceMMO.LocalPort", port.text);
                PlayerPrefs.Save();
            }
            else
            {
                PlayerPrefs.SetString("SpaceMMO.OnlinePort", port.text);
                if (tailnet || pin != null) PlayerPrefs.SetString("SpaceMMO.ServerName", ip.text.Trim());
                PlayerPrefs.Save();
            }
            return true;
        }

        private static bool IsTailnetAddress(System.Net.IPAddress ip)
        {
            var bytes = ip.GetAddressBytes();
            return bytes.Length == 4 && bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127;
        }
    }
}
