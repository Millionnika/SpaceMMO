using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SpaceMMO
{
    internal static class PilotService
    {
        [Serializable] internal sealed class Login { public string ticket, certificate; public string[] hulls; }
        [Serializable] internal sealed class Record { public string id, profile, nickname; public long revision; }
        [Serializable] private sealed class Credentials { public string login, password; }
        [Serializable] private sealed class Ticket { public string ticketId; }
        [Serializable] private sealed class Save { public string id, operation, profile; public long revision; }
        private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
            { Timeout = TimeSpan.FromSeconds(6) };
        private static readonly string Key = Environment.GetEnvironmentVariable("SPACE_SERVER_KEY");
        private static readonly string Service = Environment.GetEnvironmentVariable("SPACE_API") ?? "http://127.0.0.1:5087";
        public static bool Configured => !string.IsNullOrEmpty(Key);
        private const string Internal = "http://127.0.0.1:5087/internal/";

        private static async Task<string> Post(string url, string json, bool server)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            if (server) request.Headers.Add("X-Space-Server", Key);
            using var response = await (server ? Http : accounts).SendAsync(request).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new ServiceException(response.StatusCode);
            return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        internal sealed class ServiceException : Exception
        {
            internal readonly HttpStatusCode Code;
            public ServiceException(HttpStatusCode code) : base("Account service HTTP " + (int)code) => Code = code;
        }

        private static string AccountServer;
        private static HttpClient accounts = Http;
        internal static string Certificate { get; private set; }

        internal static void Configure(string url, string pin)
        {
            if (accounts != Http) accounts.Dispose();
            accounts = Http;
            AccountServer = url;
            Certificate = null;
            if (pin == null) return;
            var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false };
            handler.ServerCertificateCustomValidationCallback = (_, cert, chain, errors) =>
            {
                if (cert == null || cert.NotAfter < DateTime.Now || cert.NotBefore > DateTime.Now) return false;
                using var sha = System.Security.Cryptography.SHA256.Create();
                var fingerprint = BitConverter.ToString(sha.ComputeHash(cert.RawData)).Replace("-", "");
                if (!string.Equals(pin, fingerprint, StringComparison.OrdinalIgnoreCase)) return false;
                return true;
            };
            accounts = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        }

        private static string AccountUrl(string action)
        {
            var uri = new Uri((AccountServer ?? Service).TrimEnd('/') + "/account/" + action);
            if (!uri.IsLoopback && uri.Scheme != "https") throw new InvalidOperationException("HTTPS required");
            return uri.AbsoluteUri;
        }

        public static async Task<Login> Authenticate(string name, string password, bool register)
        {
            string body = JsonUtility.ToJson(new Credentials { login = name, password = password });
            string result = await Post(AccountUrl(register ? "register" : "login"), body, false);
            var login = JsonUtility.FromJson<Login>(result);
            if (accounts != Http && string.IsNullOrEmpty(login.certificate))
                throw new InvalidOperationException("Missing transport certificate");
            Certificate = login.certificate;
            return login;
        }

        public static Task Logout(string ticket) =>
            Post(AccountUrl("logout"), JsonUtility.ToJson(new Ticket { ticketId = ticket }), false);

        public static async Task<Record> Redeem(Guid ticket)
        {
            string result = await Post(Internal + "redeem", JsonUtility.ToJson(new Ticket { ticketId = ticket.ToString() }), true);
            return JsonUtility.FromJson<Record>(result);
        }

        // Writes for the same pilot must finish before the next login reads its revision.
        private static readonly System.Collections.Generic.Dictionary<Guid,Task> Pending = new();
        public static bool Saving(Guid id) => Pending.TryGetValue(id, out var job) && !job.IsCompletedSuccessfully;

        public static void Queue(Guid id, long revision, string profile)
        {
            Pending.TryGetValue(id, out var previous);
            string body = JsonUtility.ToJson(new Save { id = id.ToString(), profile = profile,
                revision = revision, operation = Guid.NewGuid().ToString() });
            Pending[id] = Write(previous, body);
        }

        private static async Task Write(Task previous, string body)
        {
            if (previous != null) await previous.ConfigureAwait(false);
            for (int attempt = 0; ; attempt++)
            {
                try { await Post(Internal + "save", body, true).ConfigureAwait(false); return; }
                catch (ServiceException e) when (e.Code == HttpStatusCode.Conflict)
                {
                    Debug.LogError("SpaceMMO: profile revision conflict. Writes stopped for this pilot.");
                    throw;
                }
                catch (Exception)
                {
                    if (attempt == 0) Debug.LogWarning("SpaceMMO: profile save delayed, retrying.");
                    await Task.Delay(3000).ConfigureAwait(false);
                }
            }
        }

        public static void Drain()
        {
            try { if (!Task.WhenAll(Pending.Values).Wait(5000)) Debug.LogError("SpaceMMO: profile writes pending on exit"); }
            catch (AggregateException) { Debug.LogError("SpaceMMO: failed to flush profiles"); }
        }
    }
}
