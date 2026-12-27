using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using static SpaceMMO.SnapshotCodec;

namespace SpaceMMO
{
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed partial class PrototypeNetwork : MonoBehaviour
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
        internal const ushort Protocol = 34;
        internal byte HullIndex => authority.HullIndex;
        internal bool Synced => !IsRemoteClient || hasSnapshot;

        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private string listenAddress = "127.0.0.1";
        internal string ServerAddress => PlayerPrefs.GetString("SpaceMMO.ServerName", PlayerPrefs.GetString(GameTransport.AddressKey, address));
        internal int ServerPort => PlayerPrefs.GetInt(GameTransport.PortKey, port);
        private string failure;
        internal bool ShowConnectionError { get; set; }
        internal System.Guid Ticket;
        private bool requireLogin;
        private float nextHeartbeat;
        private System.Threading.Tasks.Task heartbeat;

        internal string ConfigureEndpoint(string ip, string number, bool host) =>
            GameTransport.ConfigureEndpoint(ip, number, host);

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
            manager.NetworkConfig.ProtocolVersion = Protocol;
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            received.Pilot = FlightAuthority.NoPilot;
        }

        private void Awake()
        {
            manager ??= GetComponent<NetworkManager>();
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
                    PeerCount = Nearby(authority, fleet.Ships, Peers, PeerShots, out PeerShotCount, visibilityMargin);
                }
                if (dedicated && requireLogin && Time.unscaledTime >= nextHeartbeat && (heartbeat == null || heartbeat.IsCompleted))
                {
                    nextHeartbeat = Time.unscaledTime + 2f;
                    heartbeat = PilotService.Heartbeat(((UnityTransport)manager.NetworkConfig.NetworkTransport).ConnectionData.Port);
                }
                fleet.Step(deltaTime);
            }
            else if (!IsRemoteClient && !dedicated) authority.Step(deltaTime);

            if (!IsRemoteClient) Sectors.TickIdle(deltaTime);
            if (dedicated) Sectors.SaveWorld(false);
            if (Time.unscaledTime >= nextSave)
            {
                nextSave = Time.unscaledTime + 1;
                if (dedicated && requireLogin)
                {
                    PilotService.RetryDue();
                    foreach (var pair in fleet.Clients)
                    {
                        var profile = pair.Value.Ship.Profile;
                        if (profile == null || !PilotService.ShouldDisconnect(profile.Key)) continue;
                        manager.DisconnectClient(pair.Key, "Сохранение профиля приостановлено. Повторите вход позже.");
                        break;
                    }
                }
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
            if (manager.IsConnectedClient && IsRemoteClient && hasSnapshot) SendCrew();
            if (!manager.IsServer) return;
            foreach (var pair in fleet.Clients)
            {
                if (!manager.ConnectedClients.ContainsKey(pair.Key)) continue;
                var member = pair.Value;
                if (!member.ReceivedCrew && Time.unscaledTime < member.NextInitialSnapshot) continue;
                member.NextInitialSnapshot = Time.unscaledTime + .5f;
                using var writer = new FastBufferWriter(1200, Allocator.Temp, 60000);
                WriteSnapshot(writer, pair.Value, fleet.Ships);
                manager.CustomMessagingManager.SendNamedMessage(SnapshotMessage, pair.Key, writer,
                    member.ReceivedCrew && writer.Length <= 1200 ? NetworkDelivery.UnreliableSequenced : NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

    }
}
