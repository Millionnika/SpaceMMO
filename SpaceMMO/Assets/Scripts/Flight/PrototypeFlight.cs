using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace SpaceMMO
{
    public sealed partial class PrototypeFlight : MonoBehaviour
    {
        [SerializeField] private Transform ship;
        [SerializeField] private Camera flightCamera;
        [SerializeField] private Camera interiorCamera;
        [SerializeField] private Camera windowCamera;
        [SerializeField] private HullDefinition hull;
        private readonly FlightInput input = new();
        private ShipAssembly assembly;
        [SerializeField, Range(0f, 20f)] private float pilotLookDown = 7f;
        [SerializeField, Range(40f, 100f)] private float windowFieldOfView = 75f;
        [SerializeField, Tooltip("Начало и конец затухания щитов мобов, ед. Unity")]
        private Vector2 mobShieldFade = new Vector2(18f, 55f);
        [SerializeField, Min(1f), Tooltip("Размер корабля на экране в пикселях для полной детализации")]
        private float fullDetailPixels = 64f;
        [SerializeField] private Transform bridgeInterior;
        [SerializeField] private Vector3 bridgeOffsetOnShip = new Vector3(0f, 0f, -3.4f);
        [SerializeField] private CharacterController player;
        [SerializeField] private Transform console;
        [SerializeField] private Transform gunConsole;
        [SerializeField] private Transform captainConsole;
        [SerializeField] private Transform shell;
        [SerializeField] private PrototypeMinimap minimap;
        [SerializeField] private PrototypeNetwork network;
        [SerializeField] private Transform otherCrew;
        [SerializeField] private Transform drone;
        [SerializeField] private MobDefinition startingMob;
        [SerializeField] private Transform startingMobPoint;
        private DefenseConfig startingDefense;
        [SerializeField] private Transform reserveDrone;
        [SerializeField] private GameObject targetIndicator;
        [SerializeField] private Vector2 dronePatrol = new Vector2(4f, 3f);
        [SerializeField, Min(2f)] private float dronePatrolPeriod = 28f;
        [SerializeField, Min(.1f)] private float droneRespawnDelay = 3f;
        [SerializeField, Min(0.1f)] private float orbitSpeed = 4f;
        [SerializeField] private Vector3 orbitRadii = new Vector3(6f, 10f, 14f);
        [SerializeField, Min(1f)] private float droneClickRadius = 24f;
        [SerializeField, Min(0.1f)] private float walkSpeed = 4f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.15f;
        [SerializeField, Min(0.1f)] private float consoleRange = 2.4f;
        [SerializeField] private DefenseConfig droneDefense;
        [SerializeField, Tooltip("Стартовое оснащение прототипа: щит добавляется к базовому щиту корпуса.")]
        private DefenseConfig shipDefense;
        private bool resuming;
        private Vector2[] originalCenters;
        private DroneOrbit firstTemplate, secondTemplate;
        [SerializeField, Min(1)] private int shellDamage = 25;
        [SerializeField, Min(1f)] private float gunRange = 16f;
        [SerializeField, Min(0.1f)] private float fireInterval = 1.15f;
        [SerializeField, Min(0.1f)] private float shellTravelTime = 0.65f;
        [SerializeField, Range(40f, 100f)] private float gunFieldOfView = 72f;
        [SerializeField] private Vector3 gunViewOffset = new Vector3(0f, 1.55f, 2.35f);
        [SerializeField] private GameObject gunReticle;
        [Header("Audio SFX")]
        [SerializeField] private AudioClip railShotClip;
        [SerializeField] private AudioClip missileShotClip;
        [SerializeField] private AudioClip explosionClip;
        [Header("NPC Variants")]
        [SerializeField] private GameObject[] patrolShipVariants;
        [SerializeField] private MobDefinition[] patrolMobs;

        private LineRenderer rangeRing;
        private FlightCameras cameras;
        private Vector3 shipVisualCenterLocal;

        private float pitch;
        private bool piloting;
        private bool gunning;
        private bool sight;
        private const string TacticalViewKey = "SpaceMMO.TacticalView";
        private bool tacticalView;
        private bool followingPointer;
        private bool hidePointerRoute;
        private float pointerPressedAt;
        private const float PointerHoldDelay = .16f;
        private Vector2 lastPointerDestination;
        private float nextPointerCourseTime;
        private const float PointerCourseInterval = .1f;
        [SerializeField] private CrewOverview overview;
        private float gunYaw;
        private float gunPitch;
        [SerializeField] private ItemDefinition[] startingWeapons;
        [SerializeField, HideInInspector] private RailgunConfig[] railguns;
        private ProjectileView projectiles;
        private const float sensorRange = 10f / SpaceUnits.Kilometres;
        [SerializeField] private MobMotion patrolMotion = new();
        [SerializeField] private RailgunConfig droneGun;
        [SerializeField, Min(0)] private float alertRange = 9f;
        [SerializeField] private Material incomingMaterial;
        private int respawns;
        private GameObject[] leadMarkers;
        [SerializeField] private CargoConfig cargoConfig;
        [SerializeField] private Texture2D railIcon, driveIcon, boosterIcon, shieldIcon;
        [SerializeField] private TMPro.TMP_FontAsset inventoryFont;
        [SerializeField] private Transform berth;
        [SerializeField] private SectorDefinition sector;
        private static (SectorDefinition sector, Vector2 position, float heading, HullDefinition hull, SectorDefinition origin,
            Vector3 localPosition, Quaternion localRotation, float pitch, float zoom, PrototypeNetwork session) pendingJump;
        private SectorDefinition sectorCatalogRoot;
        private Vector2? arrivalPosition;
        private float arrivalHeading;
        private bool jumping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPendingJump() => pendingJump = default;
        [SerializeField] private Light sectorSun;
        [SerializeField] private GameObject explosionPrefab;
        private BridgeStations stations;

        [SerializeField] private DefenseConfig escortDefense, heavyDefense;
        private SpawnLayout spawnLayout;
        private Vector2[] patrolCenters =
        {
            new Vector2(-3, 14), new Vector2(63, 22), new Vector2(26, -28),
            new Vector2(-36, 46), new Vector2(10, 58),
            new Vector2(-70, -32), new Vector2(94, -60), new Vector2(-96, 69),
            new Vector2(-54, -8), new Vector2(58, 62),
            new Vector2(155, 76), new Vector2(-162, -78), new Vector2(163, -94),
            new Vector2(118, 22), new Vector2(-124, 18)
        };
        private DefenseConfig[] patrolTypes;
        private SectorContactsView displayedContacts;
        private PatrolPresentation patrolPresentation;
        private SectorTraffic traffic;
        private SectorMap sectorMap;
        private DockPanel dock;
        private ControlHintsHud hintsHud;
        private bool atStore;
        private Goods goods;
        private PilotProfile profile;
        private CargoPanel inventory;
        private bool restoreCursor;
        private bool cursorReleased;
        private bool menuCursorCaptured;
        private GameMenu menu;

        private Vector2 StationPoint(Transform station) => station != null
            ? BridgePoint(station.position)
            : new Vector2(float.PositiveInfinity, float.PositiveInfinity);

        [SerializeField, Tooltip("Корабли, доступные в ангаре тестового игрока.")]
        private HullDefinition[] ownedHulls;
        private HullDefinition[] availableHulls;
        private MainMenuUi mainMenu;
        private HangarMenu hangar;
        private ShipShieldEffect playerShield;
        private CombatAudio combatAudio;
        private GameObject hudRoot;
        private bool ready;
        private bool dedicated;
        private FleetView fleetView;
        private System.Action pendingNetworkStart;
        private Vector3 prevShipPos, currShipPos;
        private Quaternion prevShipRot, currShipRot;
        private bool hasTickInterp;

        private void Awake()
        {
            cameras = new FlightCameras(transform, flightCamera, interiorCamera, windowCamera);
            GameSettings.LoadAndApply();
            if (windowCamera) windowCamera.fieldOfView = windowFieldOfView;
            EnsureEventSystem();
            var args = System.Environment.GetCommandLineArgs();
            dedicated = System.Array.IndexOf(args, "-spaceServer") >= 0;
            ownedHulls = ownedHulls == null ? null : System.Array.FindAll(ownedHulls, h => h != null);
            if (ownedHulls == null || ownedHulls.Length == 0)
            {
                if (hull == null)
                {
                    Debug.LogError("SpaceMMO: assign at least one ship to Owned Hulls.", this);
                    enabled = false;
                    return;
                }
                ownedHulls = new[] { hull };
            }
            var jump = pendingJump;
            pendingJump = default;
            if (jump.sector)
            {
                resuming = true;
                var duplicate = network.gameObject;
                network = jump.session;
                duplicate.SetActive(false);
                Destroy(duplicate);
                sector = jump.sector;
                arrivalPosition = jump.position;
                arrivalHeading = jump.heading;
            }
            sectorCatalogRoot = jump.origin ? jump.origin : sector;
            if (!sector || sector.Problem() != null)
            {
                Debug.LogError(sector ? sector.Problem() : "Select a sector in SpaceMMO", this);
                enabled = false;
                return;
            }
            if (!dedicated)
                SectorScene.Apply(sector, ship, berth, flightCamera, windowCamera, sectorSun, overview,
                    arrivalPosition, arrivalHeading);
            if (sector.spawns.Problem(sector.size) is string issue)
            {
                Debug.LogError(issue, this);
                enabled = false;
                return;
            }
            originalCenters = patrolCenters;
            spawnLayout = new SpawnLayout(sector.spawns, patrolCenters);
            patrolCenters = spawnLayout.Centers;
            goods = new Goods(cargoConfig, ownedHulls, startingMob, sectorCatalogRoot);
            if (resuming)
            {
                profile = network.LocalShip.Profile;
                goods = network.LocalShip.Cargo.Goods;
            }
            else if (!dedicated) profile = PilotProfile.Load(PilotProfile.LocalKey(), goods);
            availableHulls = ownedHulls;
            int choice = System.Array.IndexOf(args, "-spaceHull");
            if (choice >= 0 && choice + 1 < args.Length)
                hull = System.Array.Find(availableHulls, h => h.id == args[choice + 1]) ?? availableHulls[0];
            else
                hull = availableHulls[0];
#if DEVELOPMENT_BUILD
            if (!resuming && Application.isBatchMode && System.Array.IndexOf(args, "-spaceProbeAccount") >= 0)
                profile = null;
#endif
            if (jump.hull && System.Array.IndexOf(availableHulls, jump.hull) >= 0) hull = jump.hull;
            if (jump.sector || dedicated || Application.isBatchMode || choice >= 0 ||
                System.Array.IndexOf(args, "-spaceHost") >= 0 || System.Array.IndexOf(args, "-spaceClient") >= 0)
            {
                BeginFlight();
                if (jump.sector && ready && !dedicated)
                {
                    bool wasEnabled = player.enabled;
                    player.enabled = false;
                    player.transform.SetLocalPositionAndRotation(jump.localPosition, jump.localRotation);
                    player.enabled = wasEnabled;
                    pitch = jump.pitch;
                    cameras.RestoreZoom(jump.zoom);

                    network.LocalPosition = BridgePoint(player.transform.position);
                    network.LocalHeading = player.transform.localEulerAngles.y;

                    SetStation(network.HasLocalSeat, network.HasLocalGun);
                }
            }
            else
            {
                input.SetCursorCaptured(false);
                OpenMainMenu();
            }
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform.parent, false);
        }

        private void OpenMainMenu()
        {
            transform.Find("Control Hints HUD")?.gameObject.SetActive(false);
            hudRoot ??= GameObject.Find("Prototype HUD");
            if (hudRoot != null) hudRoot.SetActive(false);
            if (flightCamera != null) flightCamera.gameObject.SetActive(false);
            if (interiorCamera != null) interiorCamera.gameObject.SetActive(false);
            if (windowCamera != null) windowCamera.enabled = false;
            cameras.SetMenuClearCamera(true);
            int sh = shipDefense != null ? shipDefense.shield : 0;
            mainMenu = new MainMenuUi(transform, inventoryFont, ship,
                onContinue: () =>
                {
                    if (profile != null && !string.IsNullOrEmpty(profile.lastHull))
                    {
                        var savedHull = System.Array.Find(availableHulls, h => h != null && h.id == profile.lastHull);
                        if (savedHull != null) hull = savedHull;
                    }
                    mainMenu?.Dispose();
                    mainMenu = null;
                    BeginFlight();
                },
                onPlay: () =>
                {
                    mainMenu?.Dispose();
                    mainMenu = null;
                    BeginFlight();
                },
                onHangar: () =>
                {
                    mainMenu?.SetVisible(false);
                    int idx = Mathf.Max(0, System.Array.IndexOf(availableHulls, hull));
                    int baseSh = shipDefense != null ? shipDefense.shield : 0;
                    hangar = new HangarMenu(transform, inventoryFont, availableHulls, ship, idx, baseSh);
                },
                onHost: () => LaunchWithNetwork(() => StartNetwork(true)),
                onJoin: () => LaunchWithNetwork(() => StartNetwork(false)),
                onCrew: () => LaunchWithNetwork(() => StartNetwork(false, true)),
                onQuit: QuitGame, network: network);
            if (profile != null && !string.IsNullOrEmpty(profile.lastHull))
            {
                var savedHull = System.Array.Find(availableHulls, h => h != null && h.id == profile.lastHull);
                if (savedHull != null) hull = savedHull;
            }
            mainMenu.ConfigureOnline(inventoryFont, ownedHulls, sh, (chosen, ticket) =>
            {
                hull = chosen;
                profile = null;
                network.Ticket = ticket;
                LaunchWithNetwork(() => StartNetwork(false));
            });
            mainMenu.SetContinueAvailable(profile != null && PilotProfile.HasSavedFile(profile.Key));
            mainMenu.SetShip(hull, sh);
            mainMenu.SetVisible(true, network != null ? network.MenuStatus : null);
        }

        private void LaunchWithNetwork(System.Action startAction)
        {
            pendingNetworkStart = startAction;
            mainMenu?.Dispose();
            mainMenu = null;
            BeginFlight();
        }

        private FlightAuthority world;
        private ItemDefinition[] defaultItems;
        private Vector2[] baseStations;
        private int baseShield;

        private void Start()
        {
            if (resuming) return;
            string[] args = System.Environment.GetCommandLineArgs();
            if (dedicated && System.Array.IndexOf(args, "-spaceBench") >= 0)
            {
                SectorBenchmark.Run(world, network, CreateShip, ownedHulls.Length, sector.size,
                    (centers, types) => world.ConfigureSector(centers, types, sector, droneRespawnDelay,
                        sensorRange, patrolMotion), patrolTypes);
                Application.Quit();
            }
            else if (dedicated)
            {
                Application.targetFrameRate = 60;
                if (network.StartSession(true)) Debug.Log("SpaceMMO: Dedicated server ready");
                else Application.Quit(1);
            }
#if DEVELOPMENT_BUILD
            else if (Application.isBatchMode && System.Array.IndexOf(args, "-spaceProbeAccount") >= 0)
                StartAccountProbe();
#endif
            else if (System.Array.IndexOf(args, "-spaceHost") >= 0)
                StartNetwork(true);
            else if (System.Array.IndexOf(args, "-spaceClient") >= 0)
                StartNetwork(false, System.Array.IndexOf(args, "-spaceCrew") >= 0);
        }

#if DEVELOPMENT_BUILD
        private async void StartAccountProbe()
        {
            try
            {
                var response = await PilotService.Authenticate("probe_" + System.Guid.NewGuid().ToString("N").Substring(0, 20),
                    System.Guid.NewGuid().ToString("N"), true);
                network.Ticket = System.Guid.Parse(response.ticket);
                if (!network.StartSession(false)) Application.Quit(1);
            }
            catch (System.Exception e)
            {
                Debug.LogError("Account probe failed " + e.GetType().Name);
                Application.Quit(1);
            }
        }
#endif

        private void StartNetwork(bool host, bool crew = false)
        {
            bool started = network.StartSession(host, crew);
            if (host) return;
            if (started && crew) assembly.SpawnGuest();
            if (!Application.isBatchMode) BeginConnectionScreen();
        }

        private TMPro.TMP_Text connectionLabel;
        private float connectionDeadline;
        private string connectionFailure;
        private bool waitingForConnection;

        private void BeginConnectionScreen()
        {
            var canvas = new GameObject("Ship synchronization", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var background = EveUi.Box(canvas.transform, "Background", Vector2.zero, Vector2.zero, new Color(.015f,.04f,.065f,1f));
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            connectionLabel = EveUi.Text(canvas.transform, inventoryFont, "Подключение…", Vector2.zero,
                new Vector2(560, 180), 18, EveUi.Accent);
            connectionDeadline = Time.realtimeSinceStartup + 20f;
            connectionFailure = null;
            waitingForConnection = true;
        }

        private bool WaitForShip()
        {
            if (!connectionLabel) return false;
            if (network.ShowConnectionError && connectionFailure == null)
                connectionFailure = network.MenuStatus;
            if (connectionFailure == null && network.IsRemoteClient && network.Synced)
            {
                connectionLabel.transform.parent.gameObject.SetActive(false);
                Destroy(connectionLabel.transform.parent.gameObject);
                connectionLabel = null;
                hasTickInterp = false;
                return false;
            }
            if (connectionFailure == null && Time.realtimeSinceStartup >= connectionDeadline)
            {
                connectionFailure = waitingForConnection
                    ? "Сервер не ответил. Проверьте игровой порт и VPN."
                    : "Сервер не передал данные корабля. Проверьте версию игры.";
                Debug.LogWarning("SpaceMMO: " + connectionFailure);
                network.StopSession();
            }
            if (connectionFailure == null && waitingForConnection && network.Status == "Connected - syncing")
            {
                waitingForConnection = false;
                connectionDeadline = Time.realtimeSinceStartup + 12f;
            }
            connectionLabel.text = connectionFailure != null ? connectionFailure + "\n\nEsc — вернуться в меню"
                : waitingForConnection ? "Подключение к игровому серверу…\n\nEsc — отменить"
                : "Загрузка корабля и экипажа…\n\nEsc — отменить";
            if (input.Cancel) ReturnToMainMenu();
            return true;
        }

        private bool ChangingSector => ready && !dedicated && (jumping || network.CurrentSector != sector);

        private void FixedUpdate()
        {
            if (!ready || ChangingSector) return;
            if (connectionLabel)
            {
                if (network.IsRemoteClient) network.Tick(Time.fixedDeltaTime);
                hasTickInterp = false;
                return;
            }
            var prev = network.Snapshot;
            if (!hasTickInterp)
            {
                prevShipPos = new Vector3(prev.Position.x, prev.Altitude, prev.Position.y);
                prevShipRot = Quaternion.Euler(0f, prev.Heading, 0f) * Quaternion.Euler(prev.Pitch, 0f, prev.Bank);
            }
            else
            {
                prevShipPos = currShipPos;
                prevShipRot = currShipRot;
            }
            network.Tick(Time.fixedDeltaTime);
            var curr = network.Snapshot;
            currShipPos = new Vector3(curr.Position.x, curr.Altitude, curr.Position.y);
            currShipRot = Quaternion.Euler(0f, curr.Heading, 0f) * Quaternion.Euler(curr.Pitch, 0f, curr.Bank);
            hasTickInterp = true;
            patrolPresentation?.CaptureTick(curr);
        }

        private void OnDestroy()
        {
            if (!jumping) network?.FlushProfiles();
            mainMenu?.Dispose();
            hangar?.Dispose();
            if (startingDefense != null) Destroy(startingDefense);
            inventory?.Dispose();
            sectorMap?.Dispose();
            traffic?.Dispose();
            spawnLayout?.Dispose();
            patrolPresentation?.Dispose();
        }

        private void OnDisable() => input.SetCursorCaptured(false);

        private bool TryJump()
        {
            if (jumping || !network.HasLocalSeat || network.Snapshot.Docked ||
                sector.GateAt(network.Snapshot.Position) == null) return false;
            network.RequestJump();
            return true;
        }

        private void ChangePresentation()
        {
            var state = network.Snapshot;
            pendingJump = (network.CurrentSector, state.Position, state.Heading, hull, sectorCatalogRoot,
                player.transform.localPosition, player.transform.localRotation, pitch, cameras.Zoom, network);
            jumping = true;
            network.LocalCommand = default;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private Vector2 BridgePoint(Vector3 worldPosition)
        {
            Vector3 local = bridgeInterior.InverseTransformPoint(worldPosition);
            return new Vector2(local.x, local.z);
        }

        private void OpenInventoryFromHud()
        {
            if (!ready || inventory == null || inventory.Open || !network.Synced) return;
            restoreCursor = menu.Open ? menuCursorCaptured : input.CursorCaptured;
            if (menu.Open) menu.Hide();
            inventory.Show(network.Snapshot);
            input.SetCursorCaptured(false);
            network.LocalCommand = default;
        }

        private void OpenGameMenu()
        {
            menuCursorCaptured = input.CursorCaptured;
            input.ResetLook();
            network.LocalCommand = default;
            input.SetCursorCaptured(false);
            var s = network.Snapshot;
            menu.Show(hull?.displayName, s.Speed, s.Altitude);
        }

        private void CloseGameMenu()
        {
            menu.Hide();
            input.SetCursorCaptured(menuCursorCaptured);
        }

        private void ReloadFlightScene()
        {
            // Netcode keeps its root alive by default. This scene owns its own manager.
            var scene = gameObject.scene;
            if (network && network.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(network.gameObject, scene);
            SceneManager.LoadScene(scene.name);
        }

        private void ReturnToMainMenu()
        {
            if (profile != null && world != null) profile.Flush(world, true);
            network?.FlushProfiles();
            network?.StopSession();
            input.SetCursorCaptured(false);
            ReloadFlightScene();
        }

        private void QuitGame()
        {
            if (profile != null && world != null) profile.Flush(world, true);
            network.StopSession();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

    }
}
