using UnityEngine;
using Unity.Netcode.Transports.UTP;

namespace SpaceMMO
{
    internal static class GameTransport
    {
        internal const string AddressKey = "SpaceMMO.ServerIP", PortKey = "SpaceMMO.ServerPort";
        private static bool ValidAddress(string ip, bool listen)
        {
            if (!System.Net.IPAddress.TryParse(ip, out var parsed) ||
                parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || parsed.ToString() != ip)
                return false;
            int first = parsed.GetAddressBytes()[0];
            return (first > 0 && first < 224) || (listen && ip == "0.0.0.0");
        }

        internal static string ConfigureEndpoint(string ip, string number, bool host, bool save = true)
        {
            if (!host && !ValidAddress(ip, false)) return "Введите IPv4, например 192.168.1.5";
            if (!ushort.TryParse(number, out var value) || value == 0) return "Порт от 1 до 65535";
            if (!save) return null;
            if (!host)
            {
                PlayerPrefs.DeleteKey("SpaceMMO.ServerName");
                PlayerPrefs.SetString(AddressKey, ip);
            }
            PlayerPrefs.SetInt(PortKey, value);
            PlayerPrefs.Save();
            return null;
        }

        internal static bool Configure(UnityTransport transport, bool host, bool dedicated, string address,
            ushort port, string listenAddress, int savedPort, out bool requireLogin)
        {
            requireLogin = false;
            var args = System.Environment.GetCommandLineArgs();
            string Option(string name, string fallback)
            {
                int i = System.Array.IndexOf(args, name);
                return i < 0 ? fallback : i + 1 < args.Length ? args[i + 1] : "";
            }
            bool useDefaults = dedicated || Application.isBatchMode;
            string ip = host ? "127.0.0.1" : Option("-spaceAddress", useDefaults ? address : PlayerPrefs.GetString(AddressKey, address));
            string bind = host ? Option("-spaceListen", listenAddress) : "127.0.0.1";
            string number = Option("-spacePort", (useDefaults ? port : savedPort).ToString());
            if (!ValidAddress(ip, false) || !ValidAddress(bind, true) ||
                !ushort.TryParse(number, out var value) || value == 0)
            {
                Debug.LogError("SpaceMMO: invalid IPv4 address or port");
                return false;
            }
            transport.SetConnectionData(ip, value, bind);
            transport.UseEncryption = false;
            if (dedicated && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SPACE_INTERNET_IP")))
            {
                var pem = System.Environment.GetEnvironmentVariable("SPACE_TRANSPORT_PEM");
                int split = pem?.IndexOf("-----BEGIN RSA PRIVATE KEY-----", System.StringComparison.Ordinal) ?? -1;
                if (split <= 0) return false;
                transport.SetServerSecrets(pem.Substring(0, split), pem.Substring(split));
                transport.UseEncryption = true;
            }
            else if (!host && !string.IsNullOrEmpty(PilotService.Certificate))
            {
                transport.SetClientSecrets("space.local", PilotService.Certificate);
                transport.UseEncryption = true;
            }
            if (host)
            {
                bool localTest = System.Array.IndexOf(args, "-spaceLocalTest") >= 0;
                requireLogin = dedicated && !localTest;
                if (!requireLogin && !bind.StartsWith("127.")) return false;
                if (requireLogin && !PilotService.Configured)
                {
                    Debug.LogError("SpaceMMO: set SPACE_SERVER_KEY or use -spaceLocalTest on loopback.");
                    return false;
                }
            }
            Debug.Log($"SpaceMMO: {(host ? "Listen " + bind : "Connect " + ip)}:{value}");
            return true;
        }
    }
}
