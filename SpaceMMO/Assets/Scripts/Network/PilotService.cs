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

        private static string invitationPin;
        private static bool routeReady;

        internal sealed class InvitationException : Exception { }

        internal static void Configure(string url, string pin)
        {
            Certificate = null;
            if (AccountServer == url && invitationPin == pin) return;
            if (accounts != Http) accounts.Dispose();
            accounts = Http;
            AccountServer = url;
            invitationPin = pin;
            routeReady = false;
        }

        // Probe with a credential-free GET. Never replay a registration or login POST.
        private static async Task<HttpStatusCode> Probe(Uri uri)
        {
            string pin = invitationPin;
            if (pin == null)
            {
                using var response = await Http.GetAsync(uri);
                return response.StatusCode;
            }

            routeReady = false;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool rejected = false;
                var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = attempt == 1 };
                if (handler.UseProxy) handler.Proxy = WebRequest.DefaultWebProxy;
                handler.ServerCertificateCustomValidationCallback = (_, cert, chain, errors) =>
                {
                    if (cert == null || cert.NotAfter < DateTime.Now || cert.NotBefore > DateTime.Now)
                    {
                        rejected = true;
                        return false;
                    }
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    var fingerprint = BitConverter.ToString(sha.ComputeHash(cert.RawData)).Replace("-", "");
                    rejected = !string.Equals(pin, fingerprint, StringComparison.OrdinalIgnoreCase);
                    return !rejected;
                };
                var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
                try
                {
                    using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(attempt == 0 ? 6 : 10));
                    using var response = await client.GetAsync(uri, timeout.Token);
                    if (pin != invitationPin || uri.GetLeftPart(UriPartial.Authority) != AccountServer)
                        throw new OperationCanceledException();
                    if (accounts != Http) accounts.Dispose();
                    accounts = client;
                    routeReady = true;
                    return response.StatusCode;
                }
                catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException)
                {
                    if (rejected) throw new InvitationException();
                    if (attempt != 0 || pin != invitationPin || uri.GetLeftPart(UriPartial.Authority) != AccountServer)
                        throw;
                }
                finally
                {
                    if (accounts != client) client.Dispose();
                }
            }
            throw new HttpRequestException();
        }

        internal static async Task Heartbeat(ushort port)
        {
            try { await Post(Internal + "heartbeat/" + port, "{}", true).ConfigureAwait(false); }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is ServiceException)
            {
                // Expire the status automatically. The next tick will retry.
            }
        }

        internal static async Task<bool> IsOnline(ushort port)
        {
            var uri = new Uri(new Uri(AccountUrl("login")), "/status/" + port);
            var status = await Probe(uri);
            if (status != HttpStatusCode.NoContent) throw new ServiceException(status);
            return true;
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
            string url = AccountUrl(register ? "register" : "login");
            if (invitationPin != null && !routeReady)
            {
                var status = await Probe(new Uri(new Uri(url), "/health"));
                if (status != HttpStatusCode.OK) throw new ServiceException(status);
            }
            routeReady = false;
            string result = await Post(url, body, false);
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

        private static ProfileOutbox saves;

        internal static void OpenSaves(string worldFile)
        {
            saves ??= new ProfileOutbox(worldFile + ".profiles", SendSave, Debug.LogError);
        }

        private static async Task<bool> SendSave(string body)
        {
            try
            {
                await Post(Internal + "save", body, true).ConfigureAwait(false);
                return true;
            }
            catch (ServiceException e) when (e.Code == HttpStatusCode.Conflict) { return false; }
        }

        internal static bool CanJoin(Guid id, long revision) => saves.CanJoin(id, revision);
        internal static bool ShouldDisconnect(Guid id) => saves?.ShouldDisconnect(id) == true;
        internal static bool Conflicted(Guid id) => saves?.Conflicted(id) == true;
        internal static void RetryDue() => saves?.RetryDue();

        public static void Queue(Guid id, long revision, string profile)
        {
            string body = JsonUtility.ToJson(new Save { id = id.ToString(), profile = profile,
                revision = revision, operation = Guid.NewGuid().ToString() });
            saves.Enqueue(id, revision, body);
        }

        public static void Drain() => saves?.Drain();
    }
}
