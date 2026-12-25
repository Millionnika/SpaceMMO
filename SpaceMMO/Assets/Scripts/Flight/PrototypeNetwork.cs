using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace SpaceMMO
{
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed class PrototypeNetwork : MonoBehaviour
    {
        private const string CrewMessage = "space.crew";
        private const string ActionMessage = "space.action";
        private const string SnapshotMessage = "space.snapshot";
        private const float SendInterval = 0.05f;
        private const int PointSize = 2 * sizeof(float);
        private const int CrewPayloadSize = PointSize + 5 * sizeof(float) + sizeof(int) + sizeof(byte);
        private const int ActionPayloadSize = sizeof(byte) + PointSize + sizeof(uint) + 2 * sizeof(int);
        private SectorFleet fleet;
        private HullDefinition[] hulls;
        private bool dedicated, hasPartner;
        [SerializeField, Range(2, 64)] private int maxShips = 16;
        [SerializeField, Min(0)] private float visibilityMargin = 10;
        internal PeerShip[] Peers { get; private set; }
        internal int PeerCount { get; private set; }
        internal byte HullIndex => authority.HullIndex;
        internal bool Synced => !IsRemoteClient || hasSnapshot;

        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private string listenAddress = "127.0.0.1";
        private const string AddressKey = "SpaceMMO.ServerIP", PortKey = "SpaceMMO.ServerPort";
        internal string ServerAddress => PlayerPrefs.GetString("SpaceMMO.ServerName", PlayerPrefs.GetString(AddressKey, address));
        internal int ServerPort => PlayerPrefs.GetInt(PortKey, port);
        private string failure;
        internal bool ShowConnectionError { get; set; }
        internal System.Guid Ticket;
        private bool requireLogin;

        private static bool ValidAddress(string ip, bool listen)
        {
            if (!System.Net.IPAddress.TryParse(ip, out var parsed) ||
                parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || parsed.ToString() != ip)
                return false;
            int first = parsed.GetAddressBytes()[0];
            return (first > 0 && first < 224) || (listen && ip == "0.0.0.0");
        }

        internal string ConfigureEndpoint(string ip, string number, bool host)
        {
            if (!host && !ValidAddress(ip, false)) return "Введите IPv4, например 192.168.1.5";
            if (!ushort.TryParse(number, out var value) || value == 0) return "Порт от 1 до 65535";
            if (!host)
            {
                PlayerPrefs.DeleteKey("SpaceMMO.ServerName");
                PlayerPrefs.SetString(AddressKey, ip);
            }
            PlayerPrefs.SetInt(PortKey, value);
            PlayerPrefs.Save();
            return null;
        }

        private bool ConfigureTransport(bool host)
        {
            var args = System.Environment.GetCommandLineArgs();
            string Option(string name, string fallback)
            {
                int i = System.Array.IndexOf(args, name);
                return i < 0 ? fallback : i + 1 < args.Length ? args[i + 1] : "";
            }
            bool useDefaults = dedicated || Application.isBatchMode;
            string ip = host ? "127.0.0.1" : Option("-spaceAddress", useDefaults ? address : PlayerPrefs.GetString(AddressKey, address));
            string bind = host ? Option("-spaceListen", listenAddress) : "127.0.0.1";
            string number = Option("-spacePort", (useDefaults ? port : ServerPort).ToString());
            if (!ValidAddress(ip, false) || !ValidAddress(bind, true) ||
                !ushort.TryParse(number, out var value) || value == 0)
            {
                Debug.LogError("SpaceMMO: invalid IPv4 address or port");
                return false;
            }
            var transport = GetComponent<UnityTransport>();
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
        [SerializeField] private Vector2 bridgeHalfSize = new Vector2(4.4f, 4.9f);

        private NetworkManager manager;
        private FlightAuthority authority;
        private FlightSnapshot received;
        internal FlightAuthority LocalShip => authority;
        internal SectorRegistry Sectors { get; private set; }
        private SectorDefinition receivedSector;
        private ulong sentSequence, lastSequence;
        internal SectorDefinition CurrentSector => IsRemoteClient && hasSnapshot ? receivedSector : authority.Layout;
        internal void Rebind(System.Func<byte,int,FlightAuthority> create,
            System.Func<SectorDefinition,SectorInstance> build)
        {
            fleet.create = create;
            Sectors.Create = build;
            LocalCommand = default;
        }

        private void OnApplicationQuit()
        {
            if (!dedicated) return;
            FlushProfiles();
            Sectors?.SaveWorld(true);
            PilotService.Drain();
        }

        private void OnDestroy()
        {
            Sectors?.Dispose();
            if (authority == null) return;
            Destroy(authority.Yard);
            Destroy(authority.Combat.Definition);
        }

        internal void RequestJump() => SendAction(ActionKind.Jump, default);
        private float nextSend, radarRadius, nextSave;
        private string stopSignal;
        private bool hasSnapshot;

        internal Vector2 LocalPosition { private get; set; }
        internal float LocalHeading { private get; set; }
        internal PilotCommand LocalCommand { private get; set; }
        internal Vector2 OtherPosition { get; private set; } = new Vector2(1.5f, -2f);
        internal float OtherHeading { get; private set; }
        internal bool HasOther => manager.IsHost ? fleet.Host?.Partner != null : IsRemoteClient && hasSnapshot && hasPartner;
        internal bool IsRemoteClient => manager.IsClient && !manager.IsHost;
        internal ulong LocalId => IsRemoteClient ? received.GuestPlayerId : authority.HostPlayerId;
        internal bool HasLocalSeat => (!IsRemoteClient || hasSnapshot) && Snapshot.Pilot == LocalId;
        internal bool SeatOccupied => Snapshot.Pilot != FlightAuthority.NoPilot;
        internal bool HasLocalGun => (!IsRemoteClient || hasSnapshot) && Snapshot.Gunner == LocalId;
        internal string Status { get; private set; } = "Solo";

        internal bool SessionActive => manager.IsListening || manager.ShutdownInProgress;
        internal string MenuStatus => Status switch
        {
            "Host - waiting for crew" => "Хост запущен. Ожидание экипажа",
            "Host - crew aboard" => "Хост запущен. Экипаж на борту",
            "Connecting..." => "Подключение…",
            "Connected - syncing" => "Синхронизация…",
            "Connected" => "Подключено",
            "Disconnected" => failure ?? "Соединение прервано",
            "Connection failed" => "Не удалось подключиться",
            _ => "Одиночная игра"
        };

        internal FlightSnapshot Snapshot => IsRemoteClient ? received : Capture(authority, authority.HostPlayerId);

        private static FlightSnapshot Capture(FlightAuthority authority, uint guestPlayerId)
        {
            var ship = authority.Ship;
            var combat = authority.Combat;
            return new FlightSnapshot
            {
                Position = ship.Position,
                Altitude = ship.Altitude,
                Speed = ship.Speed,
                Heading = ship.Heading,
                Pitch = ship.Pitch,
                Bank = ship.Bank,
                Waypoints = ship.Waypoints,
                WaypointCount = ship.WaypointCount,
                HasDestination = ship.Destination.HasValue,
                Destination = ship.Destination.GetValueOrDefault(),
                RouteActive = ship.RouteActive,
                Pilot = authority.Pilot,
                Captain = authority.Captain,
                SectorTime = authority.SectorTime,
                SensorRange = authority.SensorRange,
                Protected = authority.Protected,
                ShipId = authority.ShipId,
                HostPlayerId = authority.HostPlayerId,
                GuestPlayerId = guestPlayerId,
                Contacts = authority.Contacts,
                PilotTargetId = authority.PilotTarget,
                PilotAutoRetarget = authority.PilotAutoRetarget,
                GunAutoRetarget = authority.GunAutoRetarget,
                OrbitActive = authority.OrbitActive,
                OrbitPreset = authority.OrbitPreset,
                OrbitDistance = authority.OrbitDistance,
                Gunner = authority.Gunner,
                ShipShield = combat.ShipDefense.Shield,
                MaxShipShield = combat.ShipDefense.MaxShield,
                SpeedFitted = authority.SpeedFitted,
                ShieldFitted = authority.ShieldFitted,
                ShipArmor = combat.ShipDefense.Armor,
                Engine = authority.Engine,
                Booster = authority.Booster,
                Docked = authority.Docked,
                Respawns = authority.Respawns,
                Credits = authority.Cargo.Credits,
                Gold = authority.Cargo.Gold,
                CargoUsed = authority.Cargo.Used,
                Experience = authority.Cargo.Experience, Missed = authority.Cargo.Missed,
                Revision = authority.Cargo.Revision, Result = authority.Cargo.Result,
                Items = authority.Cargo.Items, Weapons = authority.Cargo.Weapons, Owned = authority.Cargo.Owned,
                CargoSlots = authority.Cargo.Slots,
                WeaponTargetId = combat.Target,
                AutoFire = combat.AutoFire,
                Rails = combat.Rails,
                ShotId = combat.ShotId,
                ShotAge = combat.ShotAge,
                ShotFlightTime = combat.FlightTime,
                ShotOrigin = combat.ShotOrigin,
                ShotEnd = combat.ShotEnd,
                ShotEndY = combat.ShotEndY,
                DronesDestroyed = authority.DronesDestroyed
            };
        }

        private enum ActionKind : byte
        {
            ClaimSeat, ReleaseSeat, Route, Resume, SelectTarget, Orbit, OrbitPreset, ClaimGunner,
            WeaponLock, AutoFire, AutoRetarget, FireManual, ToggleRail, RailRetarget, MoveCargo, Dock, Trade, ClaimCaptain, AppendRoute, Jump, Navigate, FirePlayer
        }

        internal void Initialize(FlightAuthority flightAuthority, HullDefinition[] catalog,
            System.Func<byte, int, FlightAuthority> create, bool server, float mapRadius, SectorRegistry sectors)
        {
            Sectors = sectors;
            fleet = new SectorFleet(flightAuthority, create, maxShips);
            hulls = catalog;
            dedicated = server;
            radarRadius = mapRadius;
            Peers = new PeerShip[64];
            authority = flightAuthority;
            manager = GetComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = GetComponent<UnityTransport>();
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ProtocolVersion = 34;
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            received.Pilot = FlightAuthority.NoPilot;
        }

        internal bool StartSession(bool host, bool crew = false)
        {
            if (manager.IsListening || manager.ShutdownInProgress)
                return false;

            failure = null;
            ShowConnectionError = false;
            if (!ConfigureTransport(host))
            {
                Status = "Connection failed";
                ShowConnectionError = true;
                return false;
            }
            if (dedicated)
            {
                var path = System.Environment.GetEnvironmentVariable("SPACE_WORLD_FILE");
                if (string.IsNullOrEmpty(path) && requireLogin)
                    path = System.IO.Path.Combine(Application.persistentDataPath, "Server", "world.json");
                if (!string.IsNullOrEmpty(path))
                {
                    Sectors.OpenWorld(path);
                    stopSignal = path + ".stop";
                }
            }
            authority.Release(authority.HostPlayerId);
            lastSequence = 0;
            receivedSector = null;
            nextSend = Time.unscaledTime;
            hasSnapshot = false;
            received = new FlightSnapshot { Waypoints = new Vector2[ShipSimulation.MaxWaypoints], CargoSlots = new byte[CargoConfig.MaxSlots], Items = new ushort[CargoConfig.MaxSlots], Weapons = new ushort[authority.Combat.SlotCount], Owned = new bool[hulls.Length], Contacts = new SectorContacts(new MobState[authority.Contacts.Mobs.Length]), Rails = new RailState[authority.Combat.Rails.Length], Captain = FlightAuthority.NoPilot, Pilot = FlightAuthority.NoPilot, Gunner = FlightAuthority.NoPilot };
            authority.Profile?.Flush(authority);
            var payload = new byte[Ticket == System.Guid.Empty ? 18 : 19];
            payload[0] = authority.HullIndex;
            payload[1] = (byte)(crew ? 1 : 0);
            if (Ticket == System.Guid.Empty) authority.Profile?.Key.ToByteArray().CopyTo(payload, 2);
            else
            {
                Ticket.ToByteArray().CopyTo(payload, 2);
                payload[18] = 1;
                Ticket = System.Guid.Empty;
            }
            manager.NetworkConfig.ConnectionData = payload;
            if (host && !dedicated) fleet.AddHost(authority.HullIndex);
            if (!(host ? (dedicated ? manager.StartServer() : manager.StartHost()) : manager.StartClient()))
            {
                fleet.Clear();
                Status = "Connection failed";
                ShowConnectionError = true;
                return false;
            }

            Status = host ? "Host - waiting for crew" : "Connecting...";
            var messages = manager.CustomMessagingManager;
            if (host)
            {
                messages.RegisterNamedMessageHandler(CrewMessage, ReadCrew);
                messages.RegisterNamedMessageHandler(ActionMessage, ReadAction);
            }
            else
                messages.RegisterNamedMessageHandler(SnapshotMessage, ReadSnapshot);
#if DEVELOPMENT_BUILD
            if (Application.isBatchMode && !dedicated && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spaceRouteTest") >= 0)
                StartCoroutine(SectorTravelCheck.Run(this,fleet,host,crew));
            else if (!host && Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spaceProbe") >= 0)
                StartCoroutine(Probe(crew));
#endif
            return true;
        }

#if DEVELOPMENT_BUILD
        private System.Collections.IEnumerator Probe(bool crew)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (SessionActive && !hasSnapshot && Time.realtimeSinceStartup < deadline) yield return null;
            if (!hasSnapshot) { Debug.LogError(MenuStatus); Application.Quit(1); yield break; }
            var args = System.Environment.GetCommandLineArgs();
            int jump = System.Array.IndexOf(args, "-spaceJumpTo");
            string destination = jump >= 0 && jump + 1 < args.Length ? args[jump + 1] : null;
            var gate = destination == null ? null : CurrentSector.points.Find(p =>
                p.IsGate && p.destinationSector && p.destinationSector.name == destination);
            if (destination != null && gate == null) { Debug.LogError("No matching gate"); Application.Quit(1); yield break; }
            LocalPosition = crew ? authority.GunConsole : authority.CaptainConsole;
            if (crew) RequestGun(); else RequestCaptain();
            for (int i = 0; i < 80 && SessionActive; i++)
            {
                yield return new WaitForSecondsRealtime(.25f);
                if (gate != null)
                {
                    if (CurrentSector.name == destination)
                    {
                        Debug.Log($"JUMP PASS {destination} id={received.ShipId} peers={PeerCount} t={received.SectorTime:F2}");
                        break;
                    }
                    if (!HasLocalSeat) RequestCaptain();
                    else if (CurrentSector.GateAt(received.Position) == gate) RequestJump();
                    else if (i % 4 == 0) SetDestination(gate.position, false);
                    continue;
                }
                if (i == 0 && !crew) { SelectTarget(received.Contacts.Mobs[0].Id); SetAutoFire(true); }
                if (i == 0 && crew) { SetWeaponLock(received.Contacts.Mobs[1].Id); SetDestination(new Vector2(-190, 90), false); }
                if (i == 20 && !crew)
                {
                    bool light = authority.HullIndex == 0;
                    SelectTarget(received.Contacts.Mobs[light ? 4 : 1].Id);
                    SetDestination(light ? new Vector2(26,-28) : new Vector2(-3,14), false);
                    SetAutoFire(true);
                }
                if (i == 40 && !crew && authority.HullIndex == 0) SetDestination(new Vector2(115,-60), false);
                var mob = received.Contacts.Mobs[0];
                if (PeerShotCount > 0 && PeerCount > 0)
                    Debug.Log($"PROBE peerShots={PeerShotCount} source={PeerShots[0].Source} nameBytes={Peers[0].Nickname.Length}");
                Debug.Log($"PROBE t={received.SectorTime:F2} id={received.ShipId} player={LocalId} seat={HasLocalSeat} gun={HasLocalGun} crew={HasOther} peers={PeerCount} position={received.Position} target={received.PilotTargetId} weapon={received.WeaponTargetId} mob={mob.Id}/{mob.Armor}/{mob.Shield} shots={received.Rails[0].Sequence} kills={received.DronesDestroyed} credits={received.Credits} xp={received.Experience} cargo={received.CargoUsed} guns={received.Weapons.Length}");
            }
            bool passed = hasSnapshot && (gate == null || CurrentSector.name == destination);
            StopSession();
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(passed ? 0 : 1);
        }
#endif

        private void Awake()
        {
            manager ??= GetComponent<NetworkManager>();
        }

        internal void FlushProfiles()
        {
            if (fleet == null) return;
            foreach (var actor in fleet.Ships) actor.Profile?.Flush(actor,true);
            if (!IsRemoteClient && !manager.IsHost) authority?.Profile?.Flush(authority,true);
        }

        internal void StopSession()
        {
            if (manager == null || !manager.IsListening)
                return;
            fleet?.Clear();
            PeerCount = 0;
            hasSnapshot = false;
            Status = "Solo";
            manager.Shutdown();
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            var data = request.Payload;
            if (requireLogin)
            {
                response.CreatePlayerObject = false;
                response.Approved = false;
                if (data == null || data.Length != 19 || data[18] != 1 || data[0] >= hulls.Length || data[1] != 0)
                {
                    response.Reason = "Войдите через аккаунт";
                    return;
                }
                response.Pending = true;
                StartCoroutine(ApproveTicket(request.ClientNetworkId, data, response));
                return;
            }
            response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId ||
                (data != null && data.Length == 18 && data[0] < hulls.Length && data[1] <= 1 &&
                 Join(request.ClientNetworkId, data, response));
            response.CreatePlayerObject = false;
            if (!response.Approved && string.IsNullOrEmpty(response.Reason))
                response.Reason = "Нет места или несовместимая версия";
        }

        private System.Collections.IEnumerator ApproveTicket(ulong id, byte[] payload, NetworkManager.ConnectionApprovalResponse response)
        {
            var job = PilotService.Redeem(new System.Guid(new System.ReadOnlySpan<byte>(payload, 2, 16)));
            while (!job.IsCompleted) yield return null;
            try
            {
                if (!manager.IsServer) response.Reason = "Сервер остановлен";
                else if (job.IsFaulted || job.IsCanceled)
                {
                    response.Reason = job.Exception?.GetBaseException() is PilotService.ServiceException
                        ? "Войдите в аккаунт заново" : "Сервис аккаунтов недоступен";
                }
                else
                {
                    response.Approved = Join(id, payload, response, job.Result);
                    if (!response.Approved && string.IsNullOrEmpty(response.Reason)) response.Reason = "Сервер заполнен";
                }
            }
            finally { response.Pending = false; }

        }

        private bool Join(ulong id, byte[] payload, NetworkManager.ConnectionApprovalResponse response,
            PilotService.Record record = null)
        {
            if (payload[1] == 1) return fleet.Connect(id, payload[0], true);
            var key = record == null ? new System.Guid(new System.ReadOnlySpan<byte>(payload, 2, 16)) : System.Guid.Parse(record.id);
            if (key == System.Guid.Empty) return false;
            foreach (var active in fleet.Ships)
                if (active.Profile?.Key == key)
                {
                    response.Reason = "Этот профиль уже в игре";
                    return false;
                }
            try
            {
                if (record != null && PilotService.Saving(key))
                {
                    response.Reason = "Идёт сохранение. Повторите вход";
                    return false;
                }
                var profile = record == null ? PilotProfile.Load(key, authority.Cargo.Goods, server:true)
                    : PilotProfile.FromServer(record, authority.Cargo.Goods);
                if (!profile.Owns(hulls[payload[0]]))
                {
                    response.Reason = "Корабль не куплен на сервере";
                    return false;
                }
                if (!fleet.Connect(id, payload[0], false)) return false;
                var actor = fleet.Clients[id].Ship;
                actor.LoadProfile(profile);
                actor.Nickname = record?.nickname ?? $"Pilot {actor.ShipId}";
                profile.RestoreLocation(actor, Sectors);
                profile.Flush(actor,true);
                return true;
            }
            catch (System.Exception e)
            {
                fleet.Disconnect(id);
                Debug.LogError(e.Message);
                return false;
            }
        }

        private void Connected(ulong id)
        {
            if (id == NetworkManager.ServerClientId) return;
            Status = manager.IsServer ? (HasOther ? "Host - crew aboard" : "Host - waiting for crew") : (hasSnapshot ? "Connected" : "Connected - syncing");
            if (dedicated) Debug.Log($"SpaceMMO: ships={fleet.Ships.Count} sector={fleet.Clients[id].Ship.Layout.name}");
            Debug.Log($"SpaceMMO: {Status} ({id})");
        }

        private void Disconnected(ulong id)
        {
            if (manager.IsServer)
            {
                fleet.Disconnect(id);
                if (!HasOther) Status = "Host - waiting for crew";
            }
            else
            {
                if (authority.Profile != null && !dedicated && !manager.IsHost)
                    authority.LoadProfile(PilotProfile.Load(authority.Profile.Key, authority.Cargo.Goods));
                PeerCount = 0;
                hasSnapshot = false;
                received.Pilot = FlightAuthority.NoPilot;
                if (Status != "Solo")
                {
                    failure = !string.IsNullOrEmpty(manager.DisconnectReason) ? manager.DisconnectReason :
                        Status == "Connecting..." ? "Нет ответа. Проверьте IP и порт" : "Соединение прервано";
                    Status = "Disconnected";
                    ShowConnectionError = true;
                    Debug.LogWarning($"SpaceMMO: {failure}");
                }
            }
        }

        internal void Tick(float deltaTime)
        {
            if (manager.ShutdownInProgress) return;
            if (!IsRemoteClient && !dedicated) authority.SetManual(LocalId, LocalCommand);
            if (manager.IsServer)
            {
                if (fleet.Host != null)
                {
                    fleet.Host.Position = LocalPosition;
                    fleet.Host.Heading = LocalHeading;
                    if (fleet.Host.Partner is { } partner)
                    {
                        OtherPosition = partner.Position;
                        OtherHeading = partner.Heading;
                    }
                    PeerCount = Nearby(authority, fleet.Ships, Peers, PeerShots, out PeerShotCount);
                }
                fleet.Step(deltaTime);
            }
            else if (!IsRemoteClient && !dedicated) authority.Step(deltaTime);

            if (!IsRemoteClient) Sectors.TickIdle(deltaTime);
            if (dedicated) Sectors.SaveWorld(false);
            if (Time.unscaledTime >= nextSave)
            {
                nextSave = Time.unscaledTime + 1;
                if (dedicated && stopSignal != null && System.IO.File.Exists(stopSignal))
                {
                    Debug.Log("SpaceMMO: stopping dedicated server");
                    Application.Quit();
                }
                if (manager.IsServer)
                {
                    foreach (var actor in fleet.Ships) actor.Profile?.Flush(actor);
                }
                else if (!IsRemoteClient) authority.Profile?.Flush(authority);
            }
            if (Time.unscaledTime < nextSend) return;
            nextSend = Mathf.Max(nextSend, Time.unscaledTime - SendInterval) + SendInterval;
            if (manager.IsConnectedClient && IsRemoteClient) SendCrew();
            if (!manager.IsServer) return;
            foreach (var pair in fleet.Clients)
            {
                if (!manager.ConnectedClients.ContainsKey(pair.Key)) continue;
                using var writer = new FastBufferWriter(1200, Allocator.Temp, 60000);
                WriteSnapshot(writer, pair.Value, fleet.Ships);
                manager.CustomMessagingManager.SendNamedMessage(SnapshotMessage, pair.Key, writer,
                    writer.Length <= 1200 ? NetworkDelivery.UnreliableSequenced : NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        internal void ToggleDock() => SendAction(ActionKind.Dock, default);
        internal void Trade(Deal deal, int index, ushort expected = 0, bool stack = false) =>
            SendAction(ActionKind.Trade, new Vector2((int)deal, index), (uint)expected | (stack ? 65536u : 0));
        internal void MoveCargo(int from, int to) => SendAction(ActionKind.MoveCargo, new Vector2(from, to));
        internal void RequestSeat(bool release) =>
            SendAction(release ? ActionKind.ReleaseSeat : ActionKind.ClaimSeat, LocalPosition);
        internal void SetDestination(Vector2 point, bool append) =>
            SendAction(append ? ActionKind.AppendRoute : ActionKind.Route, point);
        internal void FireAtPlayer(uint id, int slot = -1) => SendAction(ActionKind.FirePlayer, new Vector2(slot, 0), id);
        internal void Navigate(NavigationTarget kind, uint id, bool orbit) =>
            SendAction(ActionKind.Navigate, new Vector2((int)kind, orbit ? 1f : 0f), id);
        internal void ResumeRoute() => SendAction(ActionKind.Resume, default);
        internal void SelectTarget(uint target) => SendAction(ActionKind.SelectTarget, default, target);
        internal void SetOrbit(bool active) => SendAction(ActionKind.Orbit, new Vector2(active ? 1f : 0f, 0f));
        internal void SetOrbitPreset(byte preset) => SendAction(ActionKind.OrbitPreset, new Vector2(preset, 0f));
        internal void RequestCaptain() => SendAction(ActionKind.ClaimCaptain, LocalPosition);
        internal void RequestGun() => SendAction(ActionKind.ClaimGunner, LocalPosition);
        internal void SetWeaponLock(uint target) => SendAction(ActionKind.WeaponLock, default, target);
        internal void SetAutoFire(bool active) => SendAction(ActionKind.AutoFire, new Vector2(active ? 1f : 0f, 0f));
        internal void SetAutoRetarget(bool active) => SendAction(ActionKind.AutoRetarget, new Vector2(active ? 1f : 0f, 0f));
        internal void ToggleRail(int index) => SendAction(ActionKind.ToggleRail, new Vector2(index, 0));
        internal void ToggleRailRetarget(int index) => SendAction(ActionKind.RailRetarget, new Vector2(index, 0));
        internal void FireManual(Vector2 aim, float aimY = 0f) =>
            SendAction(ActionKind.FireManual, aim, (uint)Mathf.Clamp(Mathf.RoundToInt((aimY + 50f) * 500f), 0, ushort.MaxValue));

        private void SendAction(ActionKind kind, Vector2 point, uint targetId = 0)
        {
            if (!IsRemoteClient)
            {
                ApplyAction(authority, LocalId, kind, point, targetId);
                return;
            }

            if (!manager.IsConnectedClient)
                return;
            using var writer = new FastBufferWriter(ActionPayloadSize, Allocator.Temp);
            writer.WriteValueSafe(Sectors.Key(CurrentSector));
            writer.WriteValueSafe((byte)kind);
            writer.WriteValueSafe(point);
            writer.WriteValueSafe(targetId);
            writer.WriteValueSafe(received.Revision);
            manager.CustomMessagingManager.SendNamedMessage(ActionMessage, NetworkManager.ServerClientId, writer,
                NetworkDelivery.ReliableSequenced);
        }

        private void ApplyAction(FlightAuthority authority, ulong sender, ActionKind kind, Vector2 point, uint targetId)
        {
            switch (kind)
            {
                case ActionKind.FirePlayer when point.x == (int)point.x:
                    authority.FireAtPlayer(sender, targetId, (int)point.x);
                    break;
                case ActionKind.Navigate when point.x is 1f or 2f or 3f && point.y is 0f or 1f:
                    authority.Navigate(sender, (NavigationTarget)(int)point.x, targetId, point.y == 1f, fleet.Ships);
                    break;
                case ActionKind.Jump:
                    if (authority.TryTransfer(sender, Sectors))
                    {
                        authority.Profile?.Flush(authority,true);
                        if (authority == this.authority) PeerCount = 0;
                    }
                    break;
                case ActionKind.Dock:
                    authority.ToggleDock(sender);
                    break;
                case ActionKind.Trade when point.x >= 0 && point.x <= (int)Deal.Repair && point.x == (int)point.x &&
                    point.y >= 0 && point.y <= ushort.MaxValue && point.y == (int)point.y:
                    authority.Trade(sender, (Deal)(int)point.x, (int)point.y, (ushort)targetId, (targetId & 65536) != 0);
                    authority.Profile?.Flush(authority);
                    break;
                case ActionKind.MoveCargo when sender == authority.HostPlayerId && point.x == (int)point.x && point.y == (int)point.y:
                    authority.Cargo.Move((int)point.x, (int)point.y);
                    break;
                case ActionKind.ClaimCaptain when IsInsideBridge(point):
                    authority.ClaimCaptain(sender, point);
                    break;
                case ActionKind.ClaimSeat when IsInsideBridge(point):
                    authority.ClaimSeat(sender, point);
                    break;
                case ActionKind.ReleaseSeat:
                    authority.Release(sender);
                    break;
                case ActionKind.Route:
                case ActionKind.AppendRoute:
                    authority.SetDestination(sender, point, kind == ActionKind.AppendRoute);
                    break;
                case ActionKind.Resume:
                    authority.ResumeRoute(sender);
                    break;
                case ActionKind.SelectTarget:
                    authority.SelectTarget(sender, targetId);
                    break;
                case ActionKind.Orbit when point.x is 0f or 1f:
                    authority.SetOrbit(sender, point.x == 1f);
                    break;
                case ActionKind.OrbitPreset when point.x is 0f or 1f or 2f:
                    authority.SetOrbitPreset(sender, (byte)point.x);
                    break;
                case ActionKind.ClaimGunner when IsInsideBridge(point):
                    authority.ClaimGunner(sender, point);
                    break;
                case ActionKind.WeaponLock:
                    authority.SetWeaponLock(sender, targetId);
                    break;
                case ActionKind.AutoFire when point.x is 0f or 1f:
                    authority.SetAutoFire(sender, point.x == 1f);
                    break;
                case ActionKind.AutoRetarget when point.x is 0f or 1f:
                    authority.SetAutoRetarget(sender, point.x == 1f);
                    break;
                case ActionKind.ToggleRail when point.x >= 0 && point.x < authority.Combat.SlotCount && point.x == (int)point.x:
                    authority.ToggleRail(sender, (int)point.x);
                    break;
                case ActionKind.RailRetarget when point.x >= 0 && point.x < authority.Combat.SlotCount && point.x == (int)point.x:
                    authority.ToggleRailRetarget(sender, (int)point.x);
                    break;
                case ActionKind.FireManual:
                    authority.FireManual(sender, point, targetId / 500f - 50f);
                    break;
            }
        }

        private void SendCrew()
        {
            using var writer = new FastBufferWriter(CrewPayloadSize, Allocator.Temp);
            writer.WriteValueSafe(Sectors.Key(CurrentSector));
            writer.WriteValueSafe(LocalPosition);
            writer.WriteValueSafe(LocalHeading);
            writer.WriteValueSafe(LocalCommand.Throttle);
            writer.WriteValueSafe(LocalCommand.Turn);
            writer.WriteValueSafe(LocalCommand.Strafe);
            writer.WriteValueSafe(LocalCommand.Pitch);
            writer.WriteValueSafe((byte)LocalCommand.Height);
            manager.CustomMessagingManager.SendNamedMessage(CrewMessage, NetworkManager.ServerClientId, writer,
                NetworkDelivery.UnreliableSequenced);
        }

        private void ReadCrew(ulong sender, FastBufferReader reader)
        {
            if (!fleet.Clients.TryGetValue(sender, out var member) || !HasPayload(reader, CrewPayloadSize))
                return;
            reader.ReadValueSafe(out int sectorId);
            if (sectorId != Sectors.Key(member.Ship.Layout)) return;
            reader.ReadValueSafe(out Vector2 position);
            reader.ReadValueSafe(out float heading);
            reader.ReadValueSafe(out float throttle);
            reader.ReadValueSafe(out float turn);
            reader.ReadValueSafe(out float strafe);
            reader.ReadValueSafe(out float pitch);
            reader.ReadValueSafe(out byte height);
            if (height > (byte)HeightCommand.Center) return;
            if (IsInsideBridge(position) && float.IsFinite(heading))
            {
                member.Position = position;
                member.Heading = heading;
            }
            if (float.IsFinite(throttle) && float.IsFinite(turn) && float.IsFinite(strafe) && float.IsFinite(pitch))
                member.Ship.SetManual(member.Player, new PilotCommand(throttle, turn, strafe, pitch, (HeightCommand)height));
        }

        private void ReadAction(ulong sender, FastBufferReader reader)
        {
            if (!fleet.Clients.TryGetValue(sender, out var member) || !HasPayload(reader, ActionPayloadSize))
                return;
            reader.ReadValueSafe(out int sectorId);
            if (sectorId != Sectors.Key(member.Ship.Layout)) return;
            reader.ReadValueSafe(out byte kind);
            reader.ReadValueSafe(out Vector2 point);
            reader.ReadValueSafe(out uint targetId);
            reader.ReadValueSafe(out int revision);
            if ((ActionKind)kind == ActionKind.Trade && member.Ship.Cargo.Revision != revision) return;
            if (float.IsFinite(point.x) && float.IsFinite(point.y))
                ApplyAction(member.Ship, member.Player, (ActionKind)kind, point, targetId);
        }

        // Cosmetic projectile coordinates only. Gameplay positions retain full precision.
        private static void WritePoint(FastBufferWriter writer, Vector2 point)
        {
            writer.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(point.x * 64), short.MinValue, short.MaxValue));
            writer.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(point.y * 64), short.MinValue, short.MaxValue));
        }

        private static Vector2 ReadPoint(FastBufferReader reader)
        {
            reader.ReadValueSafe(out short x);
            reader.ReadValueSafe(out short y);
            return new Vector2(x, y) / 64;
        }

        internal struct PeerShip : INetworkSerializeByMemcpy
        {
            public uint Id;
            public FixedString64Bytes Nickname;
            public byte Hull;
            public Vector2 Position;
            public float Heading, Pitch, Bank, Altitude, Shield, Armor;
        }

        internal struct PeerShot : INetworkSerializeByMemcpy
        {
            public uint Source;
            public int Slot, Sequence;
            public Vector3 Start, End;
            public float Age, Duration;
        }

        internal readonly PeerShot[] PeerShots = new PeerShot[256];
        private readonly PeerShot[] outgoingShots = new PeerShot[256];
        internal int PeerShotCount;

        private int Nearby(FlightAuthority own, System.Collections.Generic.List<FlightAuthority> ships,
            PeerShip[] output, PeerShot[] shots, out int shotCount)
        {
            int count = 0;
            shotCount = 0;
            float radius = own.SensorRange + visibilityMargin;
            foreach (var actor in ships)
            {
                var sim = actor.Ship;
                if (actor == own || actor.Sector != own.Sector || (sim.Position - own.Ship.Position).sqrMagnitude > radius * radius) continue;
                if (count == output.Length) break;
                var combat = actor.Combat;
                var hp = combat.ShipDefense;
                output[count++] = new PeerShip { Id = actor.ShipId, Hull = actor.HullIndex, Position = sim.Position,
                    Nickname = actor.Nickname, Altitude = sim.Altitude,
                    Shield = hp.Shield / (float)Mathf.Max(1, hp.MaxShield),
                    Armor = hp.Armor / (float)Mathf.Max(1, hp.Armor + hp.MissingArmor),
                    Heading = sim.Heading, Pitch = sim.Pitch, Bank = sim.Bank };
                for (int slot = -1; slot < combat.SlotCount && shotCount < shots.Length; slot++)
                {
                    bool manual = slot < 0;
                    var rail = manual ? default : combat.Rails[slot];
                    float age = manual ? combat.ShotAge : rail.Age;
                    float duration = manual ? combat.FlightTime : rail.Travel;
                    int sequence = manual ? combat.ShotId : rail.Sequence;
                    if (sequence <= 0 || age >= duration) continue;
                    var start = manual ? combat.ShotOrigin : rail.Origin;
                    var end = manual ? combat.ShotEnd : rail.End;
                    float endHeight = manual ? combat.ShotEndY : 0f;
                    if (!manual && rail.Target == own.ShipId) endHeight = own.Ship.Altitude;
                    shots[shotCount++] = new PeerShot {
                        Source = actor.ShipId, Slot = slot, Sequence = sequence, Age = age, Duration = duration,
                        Start = new Vector3(start.x,sim.Altitude,start.y),
                        End = new Vector3(end.x,endHeight,end.y)
                    };
                }
            }
            return count;
        }

        // Most HP values fit in one byte. Keep exact values for bosses.
        private static void WriteHealth(FastBufferWriter writer, int value)
        {
            if ((uint)value < byte.MaxValue) writer.WriteValueSafe((byte)value);
            else { writer.WriteValueSafe(byte.MaxValue); writer.WriteValueSafe(value); }
        }

        private static int ReadHealth(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte value);
            if (value != byte.MaxValue) return value;
            reader.ReadValueSafe(out int full);
            return full;
        }

        private readonly PeerShip[] outgoing = new PeerShip[64];

        internal void WriteSnapshot(FastBufferWriter writer, SectorFleet.Member member,
            System.Collections.Generic.List<FlightAuthority> ships)
        {
            var authority = member.Ship;
            var state = Capture(authority, member.Player);
            int nearby = Nearby(authority, ships, outgoing, outgoingShots, out int shotCount);
            writer.WriteValueSafe(++sentSequence);
            writer.WriteValueSafe(Sectors.Key(authority.Layout));
            writer.WriteValueSafe((ushort)state.Contacts.Mobs.Length);
            writer.WriteValueSafe((byte)nearby);
            for (int i = 0; i < nearby; i++) writer.WriteValueSafe(outgoing[i]);
            writer.WriteValueSafe((ushort)shotCount);
            for (int i = 0; i < shotCount; i++) writer.WriteValueSafe(outgoingShots[i]);
            writer.WriteValueSafe((ushort)authority.Combat.SlotCount);
            writer.WriteValueSafe((byte)state.WaypointCount);
            writer.WriteValueSafe(state.Position);
            writer.WriteValueSafe(state.Altitude);
            writer.WriteValueSafe(state.Speed);
            writer.WriteValueSafe(state.Heading);
            writer.WriteValueSafe(state.Pitch);
            writer.WriteValueSafe(state.Bank);
            writer.WriteValueSafe(state.Destination);
            writer.WriteValueSafe(state.HasDestination);
            writer.WriteValueSafe(state.RouteActive);
            writer.WriteValueSafe(state.Pilot);
            writer.WriteValueSafe(state.SectorTime);
            writer.WriteValueSafe(state.Protected);
            writer.WriteValueSafe(state.ShipId);
            writer.WriteValueSafe(state.HostPlayerId);
            writer.WriteValueSafe(state.GuestPlayerId);
            writer.WriteValueSafe(state.SensorRange);
            writer.WriteValueSafe(state.PilotTargetId);
            writer.WriteValueSafe(state.PilotAutoRetarget);
            writer.WriteValueSafe(state.GunAutoRetarget);
            writer.WriteValueSafe(state.OrbitActive);
            writer.WriteValueSafe(state.OrbitPreset);
            writer.WriteValueSafe(state.OrbitDistance);
            writer.WriteValueSafe(state.Gunner);
            writer.WriteValueSafe(state.Captain);
            writer.WriteValueSafe(state.ShipShield);
            writer.WriteValueSafe(state.MaxShipShield);
            writer.WriteValueSafe(state.SpeedFitted);
            writer.WriteValueSafe(state.ShieldFitted);
            writer.WriteValueSafe(state.ShipArmor);
            writer.WriteValueSafe((byte)state.Engine);
            writer.WriteValueSafe((byte)state.Booster);
            writer.WriteValueSafe(state.Docked);
            writer.WriteValueSafe(state.Respawns);
            writer.WriteValueSafe(state.Credits);
            writer.WriteValueSafe(state.Gold);
            writer.WriteValueSafe(state.CargoUsed);
            writer.WriteValueSafe(state.Experience);
            writer.WriteValueSafe(state.Missed);
            writer.WriteValueSafe(state.Revision);
            writer.WriteValueSafe((byte)state.Result);
            foreach (bool owned in state.Owned) writer.WriteValueSafe(owned);
            foreach (ushort code in state.Weapons) writer.WriteValueSafe(code);
            for (int i = 0; i < CargoConfig.MaxSlots; i++)
            {
                writer.WriteValueSafe(state.CargoSlots[i]);
                if (state.CargoSlots[i] > 0) writer.WriteValueSafe(state.Items[i]);
            }
            writer.WriteValueSafe(state.WeaponTargetId);
            writer.WriteValueSafe(state.AutoFire);
            for (int i = 0; i < authority.Combat.SlotCount; i++)
            {
                var rail = state.Rails[i];
                writer.WriteValueSafe(rail.Target);
                writer.WriteValueSafe(rail.Armed);
                writer.WriteValueSafe(rail.Retarget);
                writer.WriteValueSafe(rail.Sequence);
                writer.WriteValueSafe(rail.Age);
                writer.WriteValueSafe(rail.Origin);
                writer.WriteValueSafe(rail.End);
                byte extra = 0;
                for (int k = 1; k < RailState.MaxMultiTargets; k++)
                    if (rail.GetTarget(k) != 0) extra = (byte)k;
                writer.WriteValueSafe(extra);
                for (int k = 1; k <= extra; k++)
                    writer.WriteValueSafe(rail.GetTarget(k));
            }
            int offset = writer.Position;
            ushort visible = 0;
            writer.WriteValueSafe(visible);
            float radius = state.SensorRange + visibilityMargin;
            for (int i = 0; i < state.Contacts.Mobs.Length; i++)
            {
                var mob = state.Contacts.Mobs[i];
                bool firing = authority.Combat.ShotVisible(i);
                if (mob.ArrivalLeft > 0)
                {
                    if ((mob.Position - state.Position).sqrMagnitude <= radius * radius)
                    {
                        visible++;
                        writer.WriteValueSafe((ushort)i);
                        writer.WriteValueSafe((byte)3);
                        writer.WriteValueSafe(mob.Position);
                        writer.WriteValueSafe(mob.ArrivalLeft);
                    }
                    continue;
                }
                if (mob.Id == 0 && !firing) continue;
                var delta = mob.Position - state.Position;
                bool detail = firing || delta.sqrMagnitude <= radius * radius || authority.Tracks(mob.Id);
                // Keep the entire zoomed-out square minimap, including its corners.
                if (!detail && Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) > radarRadius) continue;
                visible++;
                writer.WriteValueSafe((ushort)i);
                writer.WriteValueSafe((byte)(firing ? 2 : detail ? 1 : 0));
                writer.WriteValueSafe(mob.Id);
                if (!detail) { WritePoint(writer, mob.Position); continue; }
                writer.WriteValueSafe(mob.Position);
                WritePoint(writer, mob.Lead - mob.Position);
                writer.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(mob.Heading, 360) * (65535f / 360)));
                writer.WriteValueSafe((sbyte)Mathf.Clamp(Mathf.RoundToInt(mob.Altitude * 40f), sbyte.MinValue, sbyte.MaxValue));
                WriteHealth(writer, mob.Armor);
                WriteHealth(writer, mob.Shield);
                if (!firing) continue;
                var shot = state.Rails[authority.Combat.SlotCount + i];
                writer.WriteValueSafe(shot.Target == 0 ? -shot.Sequence : shot.Sequence);
                writer.WriteValueSafe(shot.Age);
                writer.WriteValueSafe(shot.Travel);
                WritePoint(writer, shot.Origin);
                WritePoint(writer, shot.End);
            }
            writer.WriteValueSafe(state.ShotId);
            writer.WriteValueSafe(state.ShotAge);
            writer.WriteValueSafe(state.ShotFlightTime);
            writer.WriteValueSafe(state.ShotOrigin);
            writer.WriteValueSafe(state.ShotEnd);
            writer.WriteValueSafe(state.ShotEndY);
            writer.WriteValueSafe(state.DronesDestroyed);
            writer.WriteValueSafe(member.Partner != null);
            writer.WriteValueSafe(member.Partner?.Position ?? Vector2.zero);
            writer.WriteValueSafe(member.Partner?.Heading ?? 0f);
            for (int i = 0; i < state.WaypointCount; i++)
                writer.WriteValueSafe(state.Waypoints[i]);
            int end = writer.Position;
            writer.Seek(offset);
            writer.WriteValueSafe(visible);
            writer.Seek(end);
        }

        private void ReadSnapshot(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId || !IsRemoteClient) return;
            reader.ReadValueSafe(out ulong snapshotNumber);
            if (snapshotNumber <= lastSequence) return;
            reader.ReadValueSafe(out int sectorId);
            reader.ReadValueSafe(out ushort contacts);
            var layout = Sectors.Find(sectorId);
            if (!layout || (layout != receivedSector && Sectors.ContactCount(layout) != contacts) ||
                (layout == receivedSector && received.Contacts.Mobs.Length != contacts))
            {
                Debug.LogError("SpaceMMO: несовместимая карта сектора у клиента и сервера.");
                StopSession();
                return;
            }
            if (received.Contacts.Mobs.Length != contacts)
            {
                received.Contacts = new SectorContacts(new MobState[contacts]);
                received.Rails = new RailState[authority.Combat.SlotCount + contacts];
            }
            reader.ReadValueSafe(out byte nearby);
            if (nearby > Peers.Length) return;
            for (int i = 0; i < nearby; i++) reader.ReadValueSafe(out Peers[i]);
            PeerCount = nearby;
            reader.ReadValueSafe(out ushort shotCount);
            if (shotCount > PeerShots.Length) return;
            PeerShotCount = shotCount;
            for (int i = 0; i < shotCount; i++) reader.ReadValueSafe(out PeerShots[i]);
            reader.ReadValueSafe(out ushort slots);
            reader.ReadValueSafe(out byte points);
            if (slots != authority.Combat.SlotCount || points > ShipSimulation.MaxWaypoints) return;
            received.WaypointCount = points;
            reader.ReadValueSafe(out received.Position);
            reader.ReadValueSafe(out received.Altitude);
            reader.ReadValueSafe(out received.Speed);
            reader.ReadValueSafe(out received.Heading);
            reader.ReadValueSafe(out received.Pitch);
            reader.ReadValueSafe(out received.Bank);
            reader.ReadValueSafe(out received.Destination);
            reader.ReadValueSafe(out received.HasDestination);
            reader.ReadValueSafe(out received.RouteActive);
            reader.ReadValueSafe(out received.Pilot);
            reader.ReadValueSafe(out received.SectorTime);
            reader.ReadValueSafe(out received.Protected);
            reader.ReadValueSafe(out received.ShipId);
            reader.ReadValueSafe(out received.HostPlayerId);
            reader.ReadValueSafe(out received.GuestPlayerId);
            reader.ReadValueSafe(out received.SensorRange);
            reader.ReadValueSafe(out received.PilotTargetId);
            reader.ReadValueSafe(out received.PilotAutoRetarget);
            reader.ReadValueSafe(out received.GunAutoRetarget);
            reader.ReadValueSafe(out received.OrbitActive);
            reader.ReadValueSafe(out received.OrbitPreset);
            reader.ReadValueSafe(out received.OrbitDistance);
            reader.ReadValueSafe(out received.Gunner);
            reader.ReadValueSafe(out received.Captain);
            reader.ReadValueSafe(out received.ShipShield);
            reader.ReadValueSafe(out received.MaxShipShield);
            reader.ReadValueSafe(out received.SpeedFitted);
            reader.ReadValueSafe(out received.ShieldFitted);
            reader.ReadValueSafe(out received.ShipArmor);
            reader.ReadValueSafe(out byte engine);
            reader.ReadValueSafe(out byte booster);
            received.Engine = (ModuleState)engine;
            received.Booster = (ModuleState)booster;
            reader.ReadValueSafe(out received.Docked);
            reader.ReadValueSafe(out received.Respawns);
            reader.ReadValueSafe(out received.Credits);
            reader.ReadValueSafe(out received.Gold);
            reader.ReadValueSafe(out received.CargoUsed);
            reader.ReadValueSafe(out received.Experience);
            reader.ReadValueSafe(out received.Missed);
            reader.ReadValueSafe(out received.Revision);
            reader.ReadValueSafe(out byte receipt);
            received.Result = (Receipt)receipt;
            for (int i = 0; i < received.Owned.Length; i++) reader.ReadValueSafe(out received.Owned[i]);
            for (int i = 0; i < slots; i++) reader.ReadValueSafe(out received.Weapons[i]);
            for (int i = 0; i < CargoConfig.MaxSlots; i++)
            {
                reader.ReadValueSafe(out received.CargoSlots[i]);
                if (received.CargoSlots[i] > 0) reader.ReadValueSafe(out received.Items[i]);
                else received.Items[i] = 0;
            }
            reader.ReadValueSafe(out received.WeaponTargetId);
            reader.ReadValueSafe(out received.AutoFire);
            for (int i = 0; i < authority.Combat.SlotCount; i++)
            {
                ref var rail = ref received.Rails[i];
                reader.ReadValueSafe(out rail.Target);
                reader.ReadValueSafe(out rail.Armed);
                reader.ReadValueSafe(out rail.Retarget);
                reader.ReadValueSafe(out rail.Sequence);
                reader.ReadValueSafe(out rail.Age);
                reader.ReadValueSafe(out rail.Origin);
                reader.ReadValueSafe(out rail.End);
                rail.ClearExtraTargets();
                reader.ReadValueSafe(out byte extra);
                for (int k = 1; k <= extra; k++)
                {
                    reader.ReadValueSafe(out uint extraId);
                    rail.SetTarget(k, extraId);
                }
            }
            reader.ReadValueSafe(out ushort visible);
            int count = received.Contacts.Mobs.Length;
            System.Array.Clear(received.Contacts.Mobs, 0, count);
            System.Array.Clear(received.Rails, slots, count);
            for (int j = 0; j < visible; j++)
            {
                reader.ReadValueSafe(out ushort i);
                if (i >= count) return;
                reader.ReadValueSafe(out byte detail);
                ref var mob = ref received.Contacts.Mobs[i];
                if (detail == 3)
                {
                    reader.ReadValueSafe(out mob.Position);
                    reader.ReadValueSafe(out mob.ArrivalLeft);
                    continue;
                }
                reader.ReadValueSafe(out mob.Id);
                if (detail == 0) { mob.Position = mob.Lead = ReadPoint(reader); continue; }
                reader.ReadValueSafe(out mob.Position);
                mob.Lead = mob.Position + ReadPoint(reader);
                reader.ReadValueSafe(out ushort yaw);
                mob.Heading = yaw * (360f / 65535);
                reader.ReadValueSafe(out sbyte altByte);
                mob.Altitude = altByte / 40f;
                mob.Armor = ReadHealth(reader);
                mob.Shield = ReadHealth(reader);
                if (detail != 2) continue;
                ref var shot = ref received.Rails[authority.Combat.SlotCount + i];
                reader.ReadValueSafe(out int sequence);
                shot.Target = sequence > 0 ? received.ShipId : 0;
                shot.Sequence = Mathf.Abs(sequence);
                reader.ReadValueSafe(out shot.Age);
                reader.ReadValueSafe(out shot.Travel);
                shot.Origin = ReadPoint(reader);
                shot.End = ReadPoint(reader);
            }
            reader.ReadValueSafe(out received.ShotId);
            reader.ReadValueSafe(out received.ShotAge);
            reader.ReadValueSafe(out received.ShotFlightTime);
            reader.ReadValueSafe(out received.ShotOrigin);
            reader.ReadValueSafe(out received.ShotEnd);
            reader.ReadValueSafe(out received.ShotEndY);
            reader.ReadValueSafe(out received.DronesDestroyed);
            reader.ReadValueSafe(out hasPartner);
            reader.ReadValueSafe(out Vector2 otherPosition);
            reader.ReadValueSafe(out float otherHeading);
            OtherPosition = otherPosition;
            OtherHeading = otherHeading;
            for (int i = 0; i < received.WaypointCount; i++)
                reader.ReadValueSafe(out received.Waypoints[i]);
            receivedSector = layout;
            lastSequence = snapshotNumber;
            if (!hasSnapshot)
            {
                hasSnapshot = true;
                Status = "Connected";
                Debug.Log("SpaceMMO: Received the first ship and crew snapshot.");
            }
        }

        private static bool HasPayload(FastBufferReader reader, int size) =>
            reader.Length - reader.Position == size;

        private bool IsInsideBridge(Vector2 point) =>
            Mathf.Abs(point.x) <= bridgeHalfSize.x && Mathf.Abs(point.y) <= bridgeHalfSize.y;
    }
}
