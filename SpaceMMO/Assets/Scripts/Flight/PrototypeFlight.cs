using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpaceMMO
{
    public sealed class PrototypeFlight : MonoBehaviour
    {
        [SerializeField] private Transform ship;
        [SerializeField] private Camera flightCamera;
        [SerializeField] private Camera interiorCamera;
        [SerializeField] private Camera windowCamera;
        [SerializeField] private HullDefinition hull;
        private Vector2 pilotLookRate;
        private ShipInteriorLayout interiorLayout;
        private ShipExteriorLayout exteriorLayout;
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
        private float targetOrthoSize;
        private Vector3 shipVisualCenterLocal;
        private Camera menuClearCamera;
        private Camera backdropCamera;

        private Vector3 cameraOffset;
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
        private Quaternion pilotCameraRotation;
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
        private bool cursorCaptured;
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
        private Light rimLight;



        private void ApplySector()
        {
            var entry = sector.Entry(0, out var start);
            start = arrivalPosition ?? start;
            var position = new Vector3(start.x,0,start.y);
            flightCamera.transform.position += position - ship.position;
            ship.SetPositionAndRotation(position,Quaternion.Euler(0,arrivalPosition.HasValue ? arrivalHeading : entry.heading,0));
            if (sectorSun)
            {
                sectorSun.color = sector.sunlight;
                sectorSun.intensity = sector.intensity;
                Vector2 starPos = default;
                bool hasStar = false;
                foreach (var p in sector.points)
                    if (p.definition && p.definition.type == SpaceObjectType.Star)
                    {
                        starPos = p.position;
                        hasStar = true;
                        break;
                    }
                if (hasStar && starPos.sqrMagnitude > 1f)
                {
                    Vector3 lightDir = new Vector3(-starPos.x, 0f, -starPos.y).normalized;
                    float yaw = Mathf.Atan2(lightDir.x, lightDir.z) * Mathf.Rad2Deg;
                    sectorSun.transform.rotation = Quaternion.Euler(14f, yaw, 0f);
                }
                else
                    sectorSun.transform.rotation = Quaternion.Euler(sector.sunAngles.x, sector.sunAngles.y, 0f);

                EnsureRimLight(sectorSun.transform.eulerAngles.y);
            }
            RenderSettings.skybox = sector.skybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.22f, .44f, .64f, 1f);
            RenderSettings.ambientEquatorColor = new Color(.18f, .24f, .38f, 1f);
            RenderSettings.ambientGroundColor = new Color(.28f, .15f, .24f, 1f);
            foreach (var cam in new[] { flightCamera,windowCamera })
            {
                if (!cam) continue;
                cam.backgroundColor = sector.background;
                cam.clearFlags = sector.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            }
            bool used = false;
            foreach (var point in sector.points)
            {
                if (point.kind is SectorKind.Entry or SectorKind.Sanctuary) continue;
                var prefab = point.definition ? point.definition.prefab : point.model;
                if (!prefab && !point.IsDock) continue;
                Transform station;
                if (prefab) station = Instantiate(prefab).transform;
                else if (used) station = Instantiate(berth);
                else { station = berth; used = true; }
                float yElevation = point.overrideElevation ? point.elevation : (point.definition ? point.definition.elevation : 0f);
                station.position = new Vector3(point.position.x, prefab ? yElevation : berth.position.y + yElevation, point.position.y);
                station.name = point.Title;
                ApplyBodyPhysics(station, point);
                overview.RegisterModel(point, station);
            }
            berth.gameObject.SetActive(used);

        }

        private void EnsureRimLight(float sunYaw)
        {
            if (rimLight == null)
            {
                var go = new GameObject("EVE Rim Light");
                rimLight = go.AddComponent<Light>();
                rimLight.type = LightType.Directional;
                rimLight.shadows = LightShadows.None;
            }
            rimLight.color = new Color(.34f, .72f, 1f, 1f);
            rimLight.intensity = .52f;
            rimLight.transform.rotation = Quaternion.Euler(16f, sunYaw + 155f, 0f);
        }

        private SpaceBody[] CreateSimulationBodies(SectorDefinition sector)
        {
            var spawned = new System.Collections.Generic.List<SpaceBody>();
            foreach (var point in sector.points)
            {
                if (point.kind is SectorKind.Entry or SectorKind.Sanctuary || !point.definition) continue;
                var body = point.definition;
                if (body.backdrop || (!body.physics && !body.gravity)) continue;
                var holder = new GameObject(point.Title);
                holder.transform.position = new Vector3(point.position.x, 0f, point.position.y);
                var spaceBody = holder.AddComponent<SpaceBody>();
                holder.transform.SetParent(network.transform,true);
                spaceBody.Bind(body,true);
                spawned.Add(spaceBody);
            }
            return spawned.ToArray();
        }

        private void ApplyBodyPhysics(Transform station, SectorPoint point)
        {
            var body = point.definition;
            if (!body) return;
            bool backdrop = body.backdrop;
            if (!body.physics && !body.gravity && !backdrop) return;
            if (body.radius > 0)
            {
                float modelRadius = MeasureModelRadius(station);
                station.localScale *= body.radius / modelRadius;
            }
            var spaceBody = station.GetComponent<SpaceBody>();
            if (!spaceBody) spaceBody = station.gameObject.AddComponent<SpaceBody>();
            spaceBody.Bind(body);
            if (body.physics && body.radius > 0 && !backdrop)
            {
                var existing = station.GetComponentsInChildren<Collider>(true);
                if (existing.Length == 0)
                {
                    if (body.type is SpaceObjectType.Planet or SpaceObjectType.Star)
                        existing = new Collider[] { station.gameObject.AddComponent<SphereCollider>() };
                    else
                    {
                        var meshes = station.GetComponentsInChildren<MeshFilter>(true);
                        var created = new System.Collections.Generic.List<Collider>(meshes.Length);
                        foreach (var mf in meshes)
                        {
                            if (!mf.sharedMesh) continue;
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            mc.convex = true;
                            created.Add(mc);
                        }
                        if (created.Count == 0)
                            created.Add(station.gameObject.AddComponent<BoxCollider>());
                        existing = created.ToArray();
                    }
                }
                foreach (var col in existing)
                    col.isTrigger = body.isTrigger;
                spaceBody.RefreshColliders();
            }

        }

        private static float MeasureModelRadius(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return .5f;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float maxExtent = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
            return maxExtent > .001f ? maxExtent : .5f;
        }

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
        private float flightFarClip, sectorFarClip;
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

        private RailgunConfig[] ResolveStartingWeapons(HullDefinition hull, ItemDefinition[] startingWeapons)
        {
            var resolved = new RailgunConfig[hull.weaponSlots];
            int count = Mathf.Min(hull.weaponSlots, resolved.Length);
            bool usesItems = startingWeapons != null && startingWeapons.Length > 0;
            for (int i = 0; i < count; i++)
            {
                if (usesItems)
                {
                    var item = i < startingWeapons.Length ? startingWeapons[i] : null;
                    if (item != null && item.slot == ItemSlot.Weapon)
                        resolved[i] = item.weapon;
                }
                else if (railguns != null && i < railguns.Length)
                    resolved[i] = railguns[i];
            }
            return resolved;
        }

        private EngineThrusterEffect[] shipThrusters = System.Array.Empty<EngineThrusterEffect>();
        private int syncedWeaponRevision = int.MinValue;

        private void SyncEquippedWeaponsVisuals(ushort[] weaponCodes, int revision = int.MinValue)
        {
            float maxEquippedRange = 0f;
            if (weaponCodes != null && railguns != null && goods != null)
            {
                int count = Mathf.Min(railguns.Length, weaponCodes.Length);
                for (int i = 0; i < count; i++)
                {
                    railguns[i] = goods[weaponCodes[i]]?.weapon;
                    if (railguns[i] != null && railguns[i].range > maxEquippedRange)
                        maxEquippedRange = railguns[i].range;
                }
            }
            exteriorLayout?.SyncWeapons(railguns);
            if (maxEquippedRange > 0.1f && Mathf.Abs(maxEquippedRange - gunRange) > 0.1f)
            {
                gunRange = maxEquippedRange;
                if (rangeRing != null)
                {
                    int seg = rangeRing.positionCount;
                    for (int i = 0; i < seg; i++)
                    {
                        float a = i * (Mathf.PI * 2f / seg);
                        rangeRing.SetPosition(i, new Vector3(Mathf.Cos(a) * gunRange, 0f, Mathf.Sin(a) * gunRange));
                    }
                }
            }
            syncedWeaponRevision = revision;
        }

        private GameObject FindMissileProjectilePrefab()
        {
            if (railguns != null)
            {
                for (int i = 0; i < railguns.Length; i++)
                    if (railguns[i] != null && railguns[i].kind == WeaponKind.Missile && railguns[i].projectilePrefab != null)
                        return railguns[i].projectilePrefab;
            }
            if (goods != null)
            {
                for (int c = 1; c < 256; c++)
                {
                    var item = goods[c];
                    if (item == null) break;
                    if (item.weapon != null && item.weapon.kind == WeaponKind.Missile && item.weapon.projectilePrefab != null)
                        return item.weapon.projectilePrefab;
                }
            }
            return null;
        }

        private void ApplyHullPrefabs()
        {
            if (hull.hullModel != null)
            {
                Transform previous = ship;
                ship = Instantiate(hull.hullModel, previous.position, previous.rotation, previous.parent).transform;
                ship.localScale *= SpaceScaleCatalog.ScaleForRadius(hull.hullModel.transform, hull.visualRadius);
                exteriorLayout = ship.GetComponent<ShipExteriorLayout>();
                if (windowCamera != null && windowCamera.transform.IsChildOf(previous))
                    windowCamera.transform.SetParent(ship, true);
                previous.gameObject.SetActive(false);
            }
            if (exteriorLayout == null && ship != null)
                exteriorLayout = ship.GetComponent<ShipExteriorLayout>();
            shipThrusters = exteriorLayout != null && exteriorLayout.thrusters != null && exteriorLayout.thrusters.Length > 0
                ? exteriorLayout.thrusters
                : ship.GetComponentsInChildren<EngineThrusterEffect>(true);

            if (hull.interiorPrefab == null) return;
            if (!hull.interiorPrefab.TryGetComponent<ShipInteriorLayout>(out var layout) || layout.captainConsole == null)
            {
                Debug.LogWarning("Интерьер корпуса требует ShipInteriorLayout и точки пульта капитана. Используется мостик сцены.", hull);
                return;
            }

            Transform sceneBridge = bridgeInterior;
            interiorLayout = Instantiate(layout, sceneBridge.position, sceneBridge.rotation, sceneBridge.parent);
            bridgeInterior = interiorLayout.transform;
            player.transform.SetParent(bridgeInterior, false);
            otherCrew.SetParent(bridgeInterior, false);
            SetInteriorSpawn(interiorLayout.playerSpawn);
            console = interiorLayout.pilotConsole;
            gunConsole = interiorLayout.gunnerConsole;
            captainConsole = interiorLayout.captainConsole;
            sceneBridge.gameObject.SetActive(false);
        }

        private void SetInteriorSpawn(Transform point)
        {
            if (point == null) return;
            bool enabledBefore = player.enabled;
            player.enabled = false;
            player.transform.SetPositionAndRotation(point.position, point.rotation);
            player.enabled = enabledBefore;
        }

        private void ConfigureBridgeVisibility()
        {
            int bridgeLayer = LayerMask.NameToLayer("BridgeInterior");
            int backdropLayer = LayerMask.NameToLayer(SpaceBody.BackdropLayer);

            if (bridgeLayer >= 0 && bridgeInterior)
            {
                SetLayerTree(bridgeInterior, bridgeLayer);
                int mask = 1 << bridgeLayer;
                if (flightCamera) flightCamera.cullingMask &= ~mask;
                if (windowCamera) windowCamera.cullingMask &= ~mask;
                if (interiorCamera) interiorCamera.cullingMask |= mask;
            }

            if (backdropLayer >= 0)
            {
                int bMask = 1 << backdropLayer;
                if (flightCamera) flightCamera.cullingMask &= ~bMask;
                if (windowCamera) windowCamera.cullingMask &= ~bMask;
                EnsureBackdropCamera(backdropLayer);
            }
            if (windowCamera)
                windowCamera.farClipPlane = Mathf.Max(windowCamera.farClipPlane, 600f);

            static void SetLayerTree(Transform node, int targetLayer)
            {
                node.gameObject.layer = targetLayer;
                foreach (Transform child in node) SetLayerTree(child, targetLayer);
            }
        }

        private void EnsureBackdropCamera(int backdropLayer)
        {
            if (backdropCamera == null)
            {
                var go = new GameObject("Backdrop Camera", typeof(Camera));
                go.transform.SetParent(transform, false);
                backdropCamera = go.GetComponent<Camera>();
                backdropCamera.cullingMask = 1 << backdropLayer;
                backdropCamera.depth = -10f;
                backdropCamera.nearClipPlane = 0.5f;
                backdropCamera.farClipPlane = 2400f;
                backdropCamera.useOcclusionCulling = false;
                if (backdropCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderType = CameraRenderType.Base;
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
            backdropCamera.backgroundColor = sector != null ? sector.background : Color.black;
            backdropCamera.clearFlags = sector != null && sector.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;

            if (flightCamera != null)
                flightCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            if (windowCamera != null)
                windowCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            if (interiorCamera != null)
                interiorCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
        }

        private void UpdateBackdropStack(bool exterior)
        {
            if (backdropCamera == null) return;
            var uac = backdropCamera.GetUniversalAdditionalCameraData();
            if (uac == null) return;
            uac.cameraStack.Clear();
            if (exterior)
            {
                if (flightCamera != null) uac.cameraStack.Add(flightCamera);
            }
            else
            {
                if (windowCamera != null) uac.cameraStack.Add(windowCamera);
                if (interiorCamera != null) uac.cameraStack.Add(interiorCamera);
            }
        }

        private void SyncBackdropCamera(Camera source)
        {
            if (backdropCamera == null || source == null) return;
            backdropCamera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            backdropCamera.orthographic = source.orthographic;
            backdropCamera.orthographicSize = source.orthographicSize;
            backdropCamera.fieldOfView = source.fieldOfView;
        }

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
            if (!dedicated) ApplySector();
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
                    targetOrthoSize = flightCamera.orthographicSize = jump.zoom;

                    network.LocalPosition = BridgePoint(player.transform.position);
                    network.LocalHeading = player.transform.localEulerAngles.y;

                    SetStation(network.HasLocalSeat, network.HasLocalGun);
                }
            }
            else
            {
                SetCursorCaptured(false);
                OpenMainMenu();
            }
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform.parent, false);
        }

        private void SetMenuClearCamera(bool active)
        {
            if (active && menuClearCamera == null)
            {
                var go = new GameObject("Menu Clear Camera", typeof(Camera));
                go.transform.SetParent(transform, false);
                menuClearCamera = go.GetComponent<Camera>();
                menuClearCamera.cullingMask = 0;
                menuClearCamera.clearFlags = CameraClearFlags.SolidColor;
                menuClearCamera.backgroundColor = new Color32(4, 10, 18, 255);
                menuClearCamera.depth = -100f;
                menuClearCamera.allowHDR = false;
                menuClearCamera.allowMSAA = false;
                menuClearCamera.useOcclusionCulling = false;
                if (menuClearCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.antialiasing = AntialiasingMode.None;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
            if (menuClearCamera != null) menuClearCamera.gameObject.SetActive(active);
            if (backdropCamera != null) backdropCamera.gameObject.SetActive(!active);
        }

        private void OpenMainMenu()
        {
            transform.Find("Control Hints HUD")?.gameObject.SetActive(false);
            hudRoot ??= GameObject.Find("Prototype HUD");
            if (hudRoot != null) hudRoot.SetActive(false);
            if (flightCamera != null) flightCamera.gameObject.SetActive(false);
            if (interiorCamera != null) interiorCamera.gameObject.SetActive(false);
            if (windowCamera != null) windowCamera.enabled = false;
            SetMenuClearCamera(true);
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

        private FlightAuthority CreateShip(byte index, int ordinal)
        {
            var h = ownedHulls[index];
            var entry = sectorCatalogRoot.Entry(ordinal + (dedicated ? 0 : 1), out var spawn);
            var sim = new ShipSimulation(spawn, entry.heading, h.maxSpeed, h.acceleration, h.braking, h.turnRate,
                h.arrivalRadius, h.pilotPitchLimit, h.pilotBank);
            var layout = h.interiorPrefab != null ? h.interiorPrefab.GetComponent<ShipInteriorLayout>() : null;
            Vector2 Point(Transform station, int i)
            {
                if (layout == null) return baseStations[i];
                if (station == null) return Vector2.positiveInfinity;
                var p = layout.transform.InverseTransformPoint(station.position);
                return new Vector2(p.x, p.z);
            }
            var actor = new FlightAuthority(sim, Point(layout?.pilotConsole, 0), consoleRange,
                sector.size * .5f, CreatePatrol(drone), CreatePatrol(reserveDrone), world);
            actor.HullIndex = index;
            actor.CaptainConsole = Point(layout?.captainConsole, 2);
            var defense = Instantiate(shipDefense);
            defense.armor = h.armor;
            defense.shield = h.shield + baseShield;
            var guns = ResolveStartingWeapons(h, h.startingWeapons?.Length > 0 ? h.startingWeapons : defaultItems);
            actor.SetWeapons(Point(layout?.gunnerConsole, 1), new DroneCombat(defense, shellDamage, gunRange,
                fireInterval, shellTravelTime, guns, droneGun, alertRange));
            actor.Yard = Instantiate(cargoConfig);
            actor.Yard.ConfigureHold(h.cargoCapacity);
            actor.Cargo = new ShipCargo(actor.Yard);
            actor.GeneratorSlots = Mathf.Clamp(h.generalSlots, 0, byte.MaxValue);
            actor.JoinSector(network.Sectors.Get(sectorCatalogRoot));
            actor.Cargo.Initialize(goods, index, guns.Length);
            return actor;
        }

        private DefenseConfig[] PatrolTypes(SpawnLayout data)
        {
            var types = new DefenseConfig[data.Centers.Length];
            for (int i=0; i<types.Length; i++)
            {
                int tier = i*3 / Mathf.Max(1,data.Legacy/2);
                types[i] = tier == 0 ? droneDefense : tier == 1 ? escortDefense : heavyDefense;
            }
            return types;
        }

        private DefenseConfig StartingStats(SpawnLayout data)
        {
            if (data.Legacy == 0 || !startingMob || !startingMobPoint || !startingMob.prefab) return null;
            var first = Instantiate(droneDefense);
            first.armor = startingMob.armor;
            first.shield = startingMob.shield;
            first.rechargeDelay = startingMob.rechargeDelay;
            first.rechargePerSecond = startingMob.rechargePerSecond;
            return first;
        }

        private SectorInstance BuildSector(SectorDefinition layout)
        {
            var data = new SpawnLayout(layout.spawns, originalCenters);
            var types = PatrolTypes(data);
            var first = StartingStats(data);
            var patrols = new SectorPatrols(world.Ids,data.Centers,types,firstTemplate,secondTemplate,
                droneRespawnDelay,first ? CreatePatrol(startingMobPoint) : null,first,first ? startingMob : null,
                patrolMotion,droneGun,alertRange,patrolMobs,data,layout.size*.5f);
            var bodies = CreateSimulationBodies(layout);
            patrols.SetBodies(bodies);
            patrols.Capture(world.Combat.FlightTime);
            return new SectorInstance { Layout=layout, Patrols=patrols, Bodies=bodies, First=first ? startingMob : null,
                SensorRange=sensorRange, Spawns=data, StartingDefense=first };
        }

        private void BeginFlight()
        {
            SetMenuClearCamera(false);
            hudRoot ??= GameObject.Find("Prototype HUD");
            if (hudRoot != null) hudRoot.SetActive(true);
            transform.Find("Control Hints HUD")?.gameObject.SetActive(true);
            if (hull == null)
            {
                Debug.LogError("PrototypeFlight: не назначен корпус корабля (HullDefinition).", this);
                enabled = false;
                return;
            }
            defaultItems = startingWeapons;
            baseStations = new[] { StationPoint(console), StationPoint(gunConsole), StationPoint(captainConsole) };
            if (!dedicated) fleetView = new FleetView(ownedHulls, ship);
            ApplyHullPrefabs();
            ConfigureBridgeVisibility();
            if (hull.startingWeapons != null && hull.startingWeapons.Length > 0)
                startingWeapons = hull.startingWeapons;
            railguns = ResolveStartingWeapons(hull, startingWeapons);
            var startingEquipment = shipDefense;
            baseShield = startingEquipment != null ? startingEquipment.shield : 0;
            if (startingEquipment != null)
            {
                shipDefense = Instantiate(startingEquipment);
                shipDefense.armor = hull.armor;
                shipDefense.shield = hull.shield + startingEquipment.shield;
            }
            else
            {
                shipDefense = ScriptableObject.CreateInstance<DefenseConfig>();
                shipDefense.armor = hull.armor;
                shipDefense.shield = hull.shield;
            }

            Vector3 position = ship.position;
            var simulation = new ShipSimulation(new Vector2(position.x, position.z), ship.eulerAngles.y,
                hull.maxSpeed, hull.acceleration, hull.braking, hull.turnRate, hull.arrivalRadius,
                hull.pilotPitchLimit, hull.pilotBank);
            simulation.Inertia = Mathf.Clamp(0.24f + (1f - Mathf.Clamp01(hull.turnRate / 160f)) * 0.42f, 0.24f, 0.62f);
            var firstPatrol = firstTemplate = CreatePatrol(drone);
            var secondPatrol = secondTemplate = CreatePatrol(reserveDrone);
            var authority = new FlightAuthority(simulation, StationPoint(console),
                consoleRange, sector.size * .5f, firstPatrol, secondPatrol);
            authority.CaptainConsole = StationPoint(captainConsole);
            var primaryGun = railguns != null && railguns.Length > 0 ? railguns[0] : null;
            bool missileShip = primaryGun != null && primaryGun.kind == WeaponKind.Missile;
            int manualDmg = missileShip ? primaryGun.damage * Mathf.Max(1, primaryGun.salvoCount) : shellDamage;
            float manualRange = missileShip ? primaryGun.range : gunRange;
            float manualInterval = missileShip ? primaryGun.reload : fireInterval;
            float manualTravel = missileShip ? primaryGun.travel : shellTravelTime;
            gunRange = manualRange;
            authority.SetWeapons(StationPoint(gunConsole), new DroneCombat(
                shipDefense, manualDmg, manualRange, manualInterval, manualTravel, railguns, droneGun, alertRange));
            int count = patrolCenters.Length * 2;
            displayedContacts = new SectorContactsView(count);
            patrolTypes = PatrolTypes(spawnLayout);
            startingDefense = StartingStats(spawnLayout);
            if (resuming)
            {
                Destroy(shipDefense);
                world = authority = network.LocalShip;
                cargoConfig = world.Yard;
                shipDefense = world.Combat.Definition;
                network.Rebind(CreateShip, BuildSector);
            }
            else
            {
                world = authority;
                cargoConfig = Instantiate(cargoConfig);
                cargoConfig.ConfigureHold(hull.cargoCapacity);
                authority.Cargo = new ShipCargo(cargoConfig);
                authority.Yard = cargoConfig;
                authority.GeneratorSlots = Mathf.Clamp(hull.generalSlots, 0, byte.MaxValue);
                authority.HullIndex = (byte)System.Array.IndexOf(ownedHulls, hull);
                authority.Cargo.Initialize(goods, authority.HullIndex, railguns.Length);
                var registry = new SectorRegistry(sectorCatalogRoot,originalCenters.Length) { Create = BuildSector };
                authority.JoinSector(registry.Get(sector));
                registry.StartSimulation();
                if (profile != null)
                {
                    authority.LoadProfile(profile);
                    profile.RestoreLocation(authority,registry);
                    profile.Flush(authority, true);
                }
                network.Initialize(authority, ownedHulls, CreateShip, dedicated, minimap.MaxViewRadius, registry);
            }
            if (dedicated)
            {
                ready = true;
                return;
            }
            combatAudio = new CombatAudio(transform);
            playerShield = ShipShieldEffect.Attach(ship, hostile: false, shipDefense.shield);
            SyncEquippedWeaponsVisuals(authority.Cargo.Weapons, authority.Cargo.Revision);
            GameObject missilePrefab = FindMissileProjectilePrefab();
            projectiles = new ProjectileView(transform, shell, incomingMaterial, railguns, count,
                combatAudio, railShotClip, missileShotClip, missilePrefab);
            overview.BindOverview(network, sector, fleetView);
            overview.ConfigureWeapons(railguns.Length, inventoryFont);
            overview.OnModulesClicked = OpenInventoryFromHud;
            overview.Configure(patrolTypes, startingDefense, startingDefense != null ? startingMob.displayName : null, inventoryFont, startingMob?.icon, spawnLayout);
            targetIndicator.transform.SetParent(transform, true);
            targetIndicator.SetActive(false);
            if (targetIndicator.TryGetComponent<LineRenderer>(out var targetRing))
            {
                targetRing.startWidth = targetRing.endWidth = 0.085f;
                targetRing.startColor = targetRing.endColor = new Color(0.35f, 0.92f, 1.0f, 0.85f);
            }
            patrolPresentation = new PatrolPresentation(transform, drone, reserveDrone, targetIndicator.transform,
                patrolCenters, explosionPrefab, patrolTypes, startingDefense, patrolShipVariants, spawnLayout);
            flightFarClip = Mathf.Max(flightCamera.farClipPlane, 320f);
            flightCamera.farClipPlane = flightFarClip;
            targetOrthoSize = Mathf.Max(8f, flightCamera.orthographicSize);
            shipVisualCenterLocal = ComputeShipVisualCenter();
            rangeRing = CreateRangeRing(gunRange);
            sectorFarClip = Mathf.Max(flightFarClip, sector.size.magnitude);
            OptimizeCockpitCameras();
            traffic = new SectorTraffic(ship, drone, shell, incomingMaterial);
            if (startingDefense != null)
            {
                patrolPresentation.ReplaceFirst(startingMob, startingDefense != null ? startingDefense.shield : 40);
                drone = patrolPresentation.First(0);
            }
            minimap.SetPort(sector, inventoryFont);
            minimap.ConfigureCompactEveHud(inventoryFont);
            if (overview.GetComponentInParent<UnityEngine.UI.CanvasScaler>() is { } hudScaler)
            {
                hudScaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                hudScaler.referenceResolution = new Vector2(1280, 720);
                hudScaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            }
            minimap.InitializePatrolMarkers(patrolPresentation.Count);
            inventory = new CargoPanel(transform, cargoConfig, hull, goods,
                ship, railIcon, driveIcon, boosterIcon, shieldIcon, inventoryFont, authority.GeneratorSlots);
            inventory.Requested += network.Trade;
            inventory.MoveRequested += network.MoveCargo;
            dock = new DockPanel(transform, inventoryFont, goods, network, sector);
            hintsHud = new ControlHintsHud(transform, inventoryFont, OpenGameMenu, OpenInventoryFromHud);
            menu = new GameMenu(transform, inventoryFont, CloseGameMenu, OpenInventoryFromHud,
                () => StartNetwork(true), () => StartNetwork(false), () => StartNetwork(false, true),
                network.StopSession, ReturnToMainMenu, QuitGame, network);
            cameraOffset = flightCamera.transform.position - position;
            pilotCameraRotation = flightCamera.transform.rotation;
            targetIndicator.layer = LayerMask.NameToLayer("UI");
            leadMarkers = new GameObject[count];
            for (int i = 0; i < count; i++) leadMarkers[i] = CreateLeadMarker("Lead " + i);
            SetStation(false, false);
            ready = true;
            SetCursorCaptured(!dedicated);
            if (pendingNetworkStart != null)
            {
                var pending = pendingNetworkStart;
                pendingNetworkStart = null;
                pending.Invoke();
            }
        }

        private Vector3 ComputeShipVisualCenter()
        {
            if (ship == null) return Vector3.zero;
            var b = new Bounds(ship.position, Vector3.zero);
            bool has = false;
            foreach (var r in ship.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.GetComponent<ShipShieldEffect>() != null) continue;
                string n = r.name;
                if (n.Contains("CoreFlame") || n.Contains("OuterPlume") || n.Contains("GlowHalo")) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return has ? ship.InverseTransformPoint(b.center) : Vector3.zero;
        }

        private LineRenderer CreateRangeRing(float radius)
        {
            const int segments = 64;
            var go = new GameObject("Weapon Range Ring", typeof(LineRenderer));
            go.transform.SetParent(transform, false);
            var lr = go.GetComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = lr.endWidth = 0.08f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            Color col = new Color(0.24f, 0.88f, 0.96f, 0.36f);
            mat.SetColor("_BaseColor", col);
            mat.SetColor("_Color", col);
            lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = col;
            for (int i = 0; i < segments; i++)
            {
                float a = i * (Mathf.PI * 2f / segments);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            go.SetActive(false);
            return lr;
        }

        private GameObject CreateLeadMarker(string markerName)
        {
            var marker = Instantiate(targetIndicator, transform);
            marker.name = markerName;
            marker.transform.localScale = Vector3.one * 0.30f;
            marker.SetActive(false);
            return marker;
        }

        private void OptimizeCockpitCameras()
        {
            if (interiorCamera != null)
            {
                interiorCamera.farClipPlane = 28f;
                interiorCamera.allowMSAA = false;
                interiorCamera.allowHDR = false;
                if (interiorCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.antialiasing = AntialiasingMode.None;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
            if (windowCamera != null)
            {
                windowCamera.farClipPlane = 180f;
                windowCamera.allowMSAA = false;
                windowCamera.allowHDR = false;
                if (windowCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.antialiasing = AntialiasingMode.None;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
        }

        private DroneOrbit CreatePatrol(Transform model) =>
            new DroneOrbit(new Vector2(model.position.x, model.position.z), dronePatrol,
                dronePatrolPeriod, orbitSpeed, orbitRadii);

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
            if (network.StartSession(host, crew) && !host && crew)
            {
                player.enabled = false;
                if (interiorLayout != null)
                    SetInteriorSpawn(interiorLayout.guestSpawn != null ? interiorLayout.guestSpawn : interiorLayout.playerSpawn);
                else
                    player.transform.localPosition = new Vector3(1.5f, 0.03f, -2f);
                player.enabled = true;
            }
        }

        private bool ChangingSector => ready && !dedicated && (jumping || network.CurrentSector != sector);

        private void Update()
        {
            if (ChangingSector)
            {
                if (!jumping) ChangePresentation();
                return;
            }
            if (!ready)
            {
                mainMenu?.Tick(network != null ? network.MenuStatus : string.Empty);
                if (hangar != null)
                {
                    var choice = hangar.Tick();
                    if (hangar.BackPressed)
                    {
                        hangar.Dispose();
                        hangar = null;
                        mainMenu?.SetShip(hull, shipDefense != null ? shipDefense.shield : 0);
                        mainMenu?.SetVisible(true, network != null ? network.MenuStatus : null);
                        return;
                    }
                    if (choice == null) return;
                    hull = choice;
                    hangar.Dispose();
                    hangar = null;
                    mainMenu?.Dispose();
                    mainMenu = null;
                    BeginFlight();
                }
                return;
            }
            if (dedicated) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse?.leftButton.isPressed != true || mouse.leftButton.wasPressedThisFrame)
                followingPointer = false;
            if (network.ShowConnectionError && !Application.isBatchMode)
            {
                network.ShowConnectionError = false;
                if (!menu.Open) OpenGameMenu();
                menu.ShowNetwork();
            }
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            if (menu.Open)
            {
                if (escape)
                {
                    if (!menu.Back()) CloseGameMenu();
                }
                else
                {
                    menu.Update(network.MenuStatus, network.SessionActive,
                        mouse?.position.ReadValue() ?? Vector2.negativeInfinity,
                        mouse?.leftButton.wasPressedThisFrame == true);
                }
                return;
            }
            bool canTrade = network.HasLocalSeat && network.Snapshot.Docked;
            if (canTrade != atStore)
            {
                atStore = canTrade;
                inventory.SetDocked(canTrade);
                if (canTrade)
                {
                    if (!inventory.Open) restoreCursor = cursorCaptured;
                    SetCursorCaptured(false);
                    network.LocalCommand = default;
                }
                else
                {
                    dock.Hide();
                    inventory.Hide();
                    if (!canTrade) SetCursorCaptured(restoreCursor);
                }
            }
            bool inventoryKey = keyboard?.iKey.wasPressedThisFrame == true;
            if (canTrade && !inventory.Open)
            {
                if (keyboard?.bKey.wasPressedThisFrame == true) network.ToggleDock();
                else if (inventoryKey || dock.Tick(network.Snapshot, mouse?.position.ReadValue() ?? Vector2.negativeInfinity,
                    mouse?.leftButton.wasPressedThisFrame == true, escape))
                    inventory.Show(network.Snapshot);
                return;
            }
            if (escape && !inventory.Open && sectorMap?.Open != true)
            {
                OpenGameMenu();
                return;
            }
            bool mapKey = keyboard?.mKey.wasPressedThisFrame == true;
            if (mapKey && !inventory.Open && sectorMap == null)
                sectorMap = new SectorMap(inventoryFont, sector, patrolCenters, spawnLayout.Legacy / 2);
            if (sectorMap != null && !inventory.Open && (sectorMap.Open || mapKey))
            {
                if (!sectorMap.Open)
                {
                    restoreCursor = cursorCaptured;
                    pilotLookRate = Vector2.zero;
                    network.LocalCommand = default;
                    SetCursorCaptured(false);
                    sectorMap.Show();
                }
                else if (mapKey || keyboard?.escapeKey.wasPressedThisFrame == true)
                {
                    sectorMap.Hide();
                    SetCursorCaptured(restoreCursor);
                    return;
                }
                var flight = network.Snapshot;
                bool helm = network.HasLocalSeat && !flight.Docked;
                if (mouse != null)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel != 0f)
                        sectorMap.Zoom(mouse.position.ReadValue(), wheel);
                    if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                        sectorMap.Pan(mouse.delta.ReadValue());
                }
                if (keyboard?.rKey.wasPressedThisFrame == true)
                    sectorMap.ResetView();
                if (helm && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                    sectorMap.TryDestination(mouse.position.ReadValue(), out Vector2 destination))
                {
                    hidePointerRoute = false;
                    network.SetDestination(destination, keyboard?.shiftKey.isPressed == true);
                }
                sectorMap.Draw(network.Snapshot, helm);
                return;
            }
            if (inventoryKey && !inventory.Open && network.Synced)
            {
                restoreCursor = cursorCaptured;
                inventory.Show(network.Snapshot);
                SetCursorCaptured(false);
                network.LocalCommand = default;
                return;
            }
            if (inventory.Open)
            {
                inventory.Refresh(network.Snapshot);
                if (canTrade && keyboard != null && keyboard.bKey.wasPressedThisFrame)
                    network.ToggleDock();
                if (mouse != null)
                {
                    Vector2 point = mouse.position.ReadValue();
                    inventory.Scroll(point, mouse.scroll.ReadValue().y);
                    inventory.Pointer(point, mouse.leftButton.wasPressedThisFrame,
                        mouse.leftButton.isPressed, mouse.delta.ReadValue());
                }
                if (inventoryKey || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame && inventory.CloseHit(mouse.position.ReadValue())))
                {
                    inventory.Hide();
                    if (!canTrade) SetCursorCaptured(restoreCursor);
                }
                return;
            }
            Vector2 axes = Vector2.zero;
            bool altHeld = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (keyboard != null)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    cursorReleased = !cursorReleased;
                    pilotLookRate = Vector2.zero;
                }
                network.LocalPosition = BridgePoint(player.transform.position);
                if (keyboard.eKey.wasPressedThisFrame)
                    InteractWithStation();
                axes = new Vector2(Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed && !keyboard.shiftKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
            }

            if (piloting != network.HasLocalSeat || gunning != network.HasLocalGun)
                SetStation(network.HasLocalSeat, network.HasLocalGun);
            var snapshot = network.Snapshot;
            if (piloting && !sight && keyboard?.fKey.wasPressedThisFrame == true && TryJump()) return;
            bool canFire = gunning || (piloting && snapshot.Gunner == FlightAuthority.NoPilot);
            if (sight && !canFire)
                SetSight(false);
            if (canFire && keyboard != null && keyboard.gKey.wasPressedThisFrame)
                SetSight(!sight);
            if (keyboard?.vKey.wasPressedThisFrame == true)
            {
                if (piloting)
                {
                    if (!sight)
                    {
                        tacticalView = !tacticalView;
                        PlayerPrefs.SetInt(TacticalViewKey, tacticalView ? 1 : 0);
                    }
                    SetSight(false);
                }
                else if (gunning)
                    SetSight(!sight);
                return;
            }

            bool navigating = piloting && !sight;
            bool wantFreeCursor = cursorReleased || altHeld;
            bool usePointer = navigating && (tacticalView || wantFreeCursor || keyboard?.shiftKey.isPressed == true);
            network.LocalCommand = navigating ? ReadPilotCommand(axes, keyboard, mouse, usePointer, snapshot.Docked) : default;
            if (sight)
                UpdateGunnerControls(keyboard, mouse, wantFreeCursor);
            else if (piloting || gunning)
            {
                bool shouldCapture = !wantFreeCursor && piloting && !tacticalView;
                if (cursorCaptured != shouldCapture) SetCursorCaptured(shouldCapture);
                UpdatePilotControls(keyboard, !navigating || usePointer || wantFreeCursor ? mouse : null);
            }
            else
            {
                bool walkCapture = !wantFreeCursor;
                if (cursorCaptured != walkCapture) SetCursorCaptured(walkCapture);
                if (cursorCaptured && mouse != null)
                    Look(mouse.delta.ReadValue() * lookSensitivity);
                Vector3 move = player.transform.right * axes.x + player.transform.forward * axes.y;
                player.SimpleMove(Vector3.ClampMagnitude(move, 1f) * walkSpeed);
            }

            network.LocalPosition = BridgePoint(player.transform.position);
            network.LocalHeading = player.transform.localEulerAngles.y;
        }

        private float centerUntil;

        private PilotCommand ReadPilotCommand(Vector2 axes, Keyboard keyboard, Mouse mouse, bool usePointer, bool docked)
        {
            bool capture = !usePointer;
            bool captureChanged = cursorCaptured != capture;
            if (captureChanged)
                SetCursorCaptured(capture);

            var height = HeightCommand.Hold;
            if (keyboard != null && !docked)
            {
                // Repeat short taps across several network ticks.
                if (keyboard.xKey.isPressed) centerUntil = Time.unscaledTime + .15f;
                else if (keyboard.qKey.isPressed || keyboard.cKey.isPressed) centerUntil = 0f;
                if (Time.unscaledTime < centerUntil) height = HeightCommand.Center;
                else if (keyboard.qKey.isPressed != keyboard.cKey.isPressed)
                    height = keyboard.qKey.isPressed ? HeightCommand.Up : HeightCommand.Down;
            }

            if (usePointer || captureChanged || mouse == null || docked)
                pilotLookRate = Vector2.zero;
            else
            {
                float seconds = Mathf.Max(Time.unscaledDeltaTime, .001f);
                Vector2 motion = mouse.delta.ReadValue();
                Vector2 target = motion * (lookSensitivity / (seconds * hull.turnRate));
                target = new Vector2(Mathf.Clamp(target.x, -1f, 1f), Mathf.Clamp(-target.y, -1f, 1f));
                pilotLookRate = Vector2.Lerp(pilotLookRate, target, 1f - Mathf.Exp(-24f * seconds));
                if (pilotLookRate.sqrMagnitude < .0004f)
                    pilotLookRate = Vector2.zero;
            }
            if (height == HeightCommand.Center) pilotLookRate.y = 0f;
            return new PilotCommand(axes.y, pilotLookRate.x, axes.x, pilotLookRate.y, height);
        }

        private void InteractWithStation()
        {
            if (piloting || gunning)
                network.RequestSeat(true);
            else if (captainConsole != null && NearestStation() == captainConsole)
                network.RequestCaptain();
            else if (gunConsole != null && NearestStation() == gunConsole)
                network.RequestGun();
            else if (console != null && NearestStation() == console)
                network.RequestSeat(false);
        }

        private void UpdateGunnerControls(Keyboard keyboard, Mouse mouse, bool freeCursor)
        {
            bool captureSight = !freeCursor;
            if (cursorCaptured != captureSight)
                SetCursorCaptured(captureSight);

            var state = network.Snapshot;
            if (cursorCaptured && mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue() * lookSensitivity;
                gunYaw = Mathf.Repeat(gunYaw + look.x, 360f);
                gunPitch = Mathf.Clamp(gunPitch - look.y, -40f, 70f);
                UpdateGunCamera();
            }
            else if (!cursorCaptured && mouse != null)
            {
                // При зажатом Alt в режиме прицела позволяем нажимать кнопки HUD и [МЕНЮ].
                UpdatePilotControls(keyboard, mouse);
            }
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                network.SetWeaponLock(displayedContacts.Next(state.WeaponTargetId));
            if (cursorCaptured && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var ray = flightCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                Vector3 aimPoint = ray.GetPoint(gunRange);
                float bestAlongRay = float.MaxValue;
                var mobs = state.Contacts.Mobs;
                for (int i = 0; i < mobs.Length; i++)
                {
                    ref var mob = ref mobs[i];
                    if (mob.Id == 0) continue;
                    Vector3 center = new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);
                    float along = Vector3.Dot(center - ray.origin, ray.direction);
                    if (along <= 0f || along > gunRange * 1.15f) continue;
                    Vector3 closest = ray.origin + ray.direction * along;
                    float hitR = Mathf.Clamp(along * 0.026f, 0.72f, 1.15f);
                    if ((closest - center).sqrMagnitude <= hitR * hitR && along < bestAlongRay)
                    {
                        bestAlongRay = along;
                        aimPoint = closest;
                    }
                    Vector3 leadCenter = new Vector3(mob.Lead.x, mob.Altitude, mob.Lead.y);
                    float leadAlong = Vector3.Dot(leadCenter - ray.origin, ray.direction);
                    if (leadAlong > 0f && leadAlong <= gunRange * 1.15f)
                    {
                        Vector3 leadClosest = ray.origin + ray.direction * leadAlong;
                        if ((leadClosest - leadCenter).sqrMagnitude <= hitR * hitR && leadAlong < bestAlongRay)
                        {
                            bestAlongRay = leadAlong;
                            aimPoint = leadClosest;
                        }
                    }
                }
                network.FireManual(new Vector2(aimPoint.x, aimPoint.z), aimPoint.y);
            }
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                ToggleFire(state);
            if (gunning && keyboard != null && keyboard.tKey.wasPressedThisFrame)
                network.SetAutoRetarget(!state.GunAutoRetarget);
        }

        private int DroneOnScreen(Vector2 cursor)
        {
            Camera view = piloting && !sight && !tacticalView ? windowCamera : flightCamera;
            return displayedContacts.Pick(view, patrolPresentation, cursor, droneClickRadius);
        }

        private void UpdatePilotControls(Keyboard keyboard, Mouse mouse)
        {
            var state = network.Snapshot;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                Vector2 ptr = mouse.position.ReadValue();
                if (wheel != 0f && !overview.Preview.Contains(ptr))
                {
                    if (overview.ContainsPanel(ptr))
                        overview.Scroll(ptr, wheel);
                    else if (minimap.ContainsMap(ptr))
                        minimap.Zoom(ptr, wheel);
                    else if ((tacticalView || gunning) && !sight)
                    {
                        float notches = Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                        targetOrthoSize = Mathf.Clamp(targetOrthoSize - notches * 2.8f, 6f, 54f);
                    }
                }
            }
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                int index = overview.PickRail(mouse.position.ReadValue());
                if (index >= 0)
                    network.ToggleRailRetarget(index);
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 cursor = mouse.position.ReadValue();
                if (overview.ManeuverAt(cursor, out bool circle))
                {
                    if (piloting) NavigateSelected(state, circle);
                    return;
                }
                if (overview.PickExtra(cursor, fleetView)) return;
                if (overview.Preview.Contains(cursor) || hintsHud?.Contains(cursor) == true || overview.ContainsModules(cursor))
                    return;
                if (overview.DismissObject(cursor)) return;
                if (overview.OnPeerCard(cursor))
                {
                    fleetView.SelectedId = 0;
                    return;
                }
                int slot = overview.PickRail(cursor);
                if (slot >= 0)
                {
                    if (fleetView.SelectedId != 0) network.FireAtPlayer(fleetView.SelectedId, slot);
                    else if (overview.Inspected == null || state.Rails[slot].Armed) network.ToggleRail(slot);
                    return;
                }
                int contact = overview.Pick(cursor);
                if (contact != 0)
                    SelectContact(displayedContacts.At(contact));
                else if (overview.ContainsPanel(cursor)) return;
                else if (overview.OnFireButton(cursor))
                    ToggleFire(state);
                else if (minimap.TryGetWorldPoint(cursor, out Vector2 point))
                {
                    bool append = piloting && keyboard?.shiftKey.isPressed == true;
                    int target = append || (piloting && tacticalView) ? 0 : minimap.DroneAt(cursor);
                    if (target != 0)
                        SelectContact(displayedContacts.At(target));
                    else if (piloting)
                    {
                        hidePointerRoute = false;
                        network.SetDestination(point, append);
                    }
                }
                else
                {
                    var view = piloting && !sight && !tacticalView ? windowCamera : flightCamera;
                    if (fleetView.Pick(view, cursor)) return;
                    int target = DroneOnScreen(cursor);
                    if (target != 0)
                        SelectContact(displayedContacts.At(target));
                    else if ((tacticalView || gunning) && overview.Inspect(sector,flightCamera,cursor))
                    {
                        fleetView.SelectedId = 0;
                        return;
                    }
                    else if (piloting && tacticalView && !state.Docked)
                    {
                        followingPointer = SetPointerCourse(cursor, true);
                        if (followingPointer)
                        {
                            pointerPressedAt = Time.unscaledTime;
                            hidePointerRoute = false;
                        }
                    }
                }
            }
            else if (followingPointer && piloting && tacticalView && !state.Docked && mouse != null &&
                Time.unscaledTime - pointerPressedAt >= PointerHoldDelay)
            {
                hidePointerRoute = true;
                if (Time.unscaledTime >= nextPointerCourseTime)
                {
                    Vector2 cursor = mouse.position.ReadValue();
                    if (!overview.ContainsPanel(cursor) && overview.PickRail(cursor) < 0 &&
                        overview.Pick(cursor) == 0 && !overview.OnFireButton(cursor) &&
                        !overview.ContainsModules(cursor) && hintsHud?.Contains(cursor) != true &&
                        !minimap.TryGetWorldPoint(cursor, out _))
                        SetPointerCourse(cursor, false);
                }
            }

            if (keyboard == null)
                return;
            if (keyboard.tKey.wasPressedThisFrame)
                network.SetAutoRetarget(gunning ? !state.GunAutoRetarget : !state.PilotAutoRetarget);
            if (keyboard.spaceKey.wasPressedThisFrame)
                ToggleFire(state);
            if (keyboard.tabKey.wasPressedThisFrame)
                SelectContact(displayedContacts.Next(gunning ? state.WeaponTargetId : state.PilotTargetId));
            if (!piloting)
                return;
            if (keyboard.shiftKey.isPressed && keyboard.aKey.wasPressedThisFrame)
                NavigateSelected(state, false);
            if (keyboard.bKey.wasPressedThisFrame)
                network.ToggleDock();

            if (keyboard.rKey.wasPressedThisFrame)
                network.ResumeRoute();
            if (fleetView.SelectedId != 0 || overview.Inspected != null)
            {
                if (keyboard.oKey.wasPressedThisFrame)
                {
                    if (state.OrbitActive) network.SetOrbit(false);
                    else NavigateSelected(state, true);
                }
                return;
            }
            if (keyboard.oKey.wasPressedThisFrame)
                network.SetOrbit(!state.OrbitActive);
            if (keyboard.digit1Key.wasPressedThisFrame)
                network.SetOrbitPreset(0);
            else if (keyboard.digit2Key.wasPressedThisFrame)
                network.SetOrbitPreset(1);
            else if (keyboard.digit3Key.wasPressedThisFrame)
                network.SetOrbitPreset(2);
        }

        private bool SetPointerCourse(Vector2 cursor, bool force)
        {
            Ray ray = flightCamera.ScreenPointToRay(cursor);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
                return false;

            Vector3 hit = ray.GetPoint(distance);
            Vector2 point = new Vector2(hit.x, hit.z);
            nextPointerCourseTime = Time.unscaledTime + PointerCourseInterval;
            if (force || (point - lastPointerDestination).sqrMagnitude >= .25f)
            {
                network.SetDestination(point, false);
                lastPointerDestination = point;
            }
            return true;
        }

        private void SelectContact(uint target)
        {
            if (target == 0) return;
            overview.ClearInspection();
            fleetView.SelectedId = 0;
            if (gunning)
                network.SetWeaponLock(target);
            else
                network.SelectTarget(target);
        }

        private void NavigateSelected(FlightSnapshot state, bool orbit)
        {
            if (state.Docked) return;
            if (orbit && state.OrbitActive && overview.Inspected == null && fleetView.SelectedId == 0)
            {
                network.SetOrbit(false);
                return;
            }
            if (fleetView.SelectedId != 0)
                network.Navigate(NavigationTarget.Player, fleetView.SelectedId, orbit);
            else if (overview.Inspected is { } point)
            {
                if (point.IsStructure) network.Navigate(NavigationTarget.Structure, (uint)sector.points.IndexOf(point), orbit);
            }
            else if (state.PilotTargetId != 0)
            {
                if (orbit) network.SetOrbit(true);
                else network.Navigate(NavigationTarget.Mob, state.PilotTargetId, false);
            }
        }

        private void ToggleFire(FlightSnapshot state)
        {
            if (!gunning && state.Gunner != FlightAuthority.NoPilot) return;
            uint id = fleetView.SelectedId != 0 ? fleetView.SelectedId :
                gunning ? state.WeaponTargetId : state.PilotTargetId;
            bool stop = state.AutoFire;
            if (overview.Inspected == null && id != 0)
                for (int i = 0; i < railguns.Length; i++)
                    if (railguns[i] && (!state.Rails[i].Armed || state.Rails[i].Target != id))
                        stop = false;
            if (stop) network.SetAutoFire(false);
            else if (fleetView.SelectedId != 0) network.FireAtPlayer(id);
            else if (overview.Inspected == null) network.SetAutoFire(true);
        }

        private void FixedUpdate()
        {
            if (!ready || ChangingSector) return;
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

        private void LateUpdate()
        {
            if (!ready || dedicated || ChangingSector) return;
            var state = network.Snapshot;
            float tickAlpha = Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            Vector3 position = hasTickInterp
                ? Vector3.Lerp(prevShipPos, currShipPos, tickAlpha)
                : new Vector3(state.Position.x, state.Altitude, state.Position.y);
            Quaternion rotation = hasTickInterp
                ? Quaternion.Slerp(prevShipRot, currShipRot, tickAlpha)
                : Quaternion.Euler(0f, state.Heading, 0f) * Quaternion.Euler(state.Pitch, 0f, state.Bank);
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            if (respawns != state.Respawns)
            {
                if (explosionPrefab)
                    ExplosionEffect.Spawn(explosionPrefab, ship.position, 1.35f);
                combatAudio?.Play(explosionClip, 0.55f);
                respawns = state.Respawns;
                blend = 1f;
                hasTickInterp = false;
                overview.ClearTargets();
            }
            if (network.IsRemoteClient)
            {
                position = Vector3.Lerp(ship.position, position, blend);
                rotation = Quaternion.Slerp(ship.rotation, rotation, blend);
            }
            ship.SetPositionAndRotation(position, rotation);
            if (playerShield != null)
            {
                playerShield.SetCockpitHidden(!gunning && !sight && !tacticalView);
                Vector3? hitOrigin = null;
                for (int i = railguns.Length; i < state.Rails.Length; i++)
                {
                    var inc = state.Rails[i];
                    if (inc.Sequence > 0 && inc.Target != 0)
                    {
                        hitOrigin = new Vector3(inc.Origin.x, position.y + 0.25f, inc.Origin.y);
                        break;
                    }
                }
                playerShield.Sync(state.ShipShield, state.MaxShipShield, hitOrigin);
            }
            if (shipThrusters != null && shipThrusters.Length > 0)
            {
                float thrust = state.Docked ? 0f : Mathf.Clamp01(state.Speed / Mathf.Max(hull.maxSpeed, .1f));
                for (int i = 0; i < shipThrusters.Length; i++)
                    if (shipThrusters[i]) shipThrusters[i].SetThrust(thrust);
            }
            if (sight)
                UpdateGunCamera();
            else
            {
                Vector3 shipCenter = ship.TransformPoint(shipVisualCenterLocal);
                flightCamera.transform.position = new Vector3(shipCenter.x, shipCenter.y * 0.65f, shipCenter.z) + cameraOffset;
                if (flightCamera.orthographic && targetOrthoSize > 1f)
                    flightCamera.orthographicSize = Mathf.Lerp(flightCamera.orthographicSize, targetOrthoSize, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }
            if (rangeRing != null)
            {
                bool showRing = tacticalView && !sight && !state.Docked && (piloting || gunning);
                if (rangeRing.gameObject.activeSelf != showRing) rangeRing.gameObject.SetActive(showRing);
                if (showRing)
                {
                    Vector3 shipCenter = ship.TransformPoint(shipVisualCenterLocal);
                    rangeRing.transform.SetPositionAndRotation(shipCenter, Quaternion.identity);
                }
            }
            bool exteriorActive = gunning || sight || (piloting && tacticalView);
            if (!exteriorActive) UpdateWindowView();
            var projection = new ShipProjection(exteriorActive || !windowCamera ? flightCamera : windowCamera, fullDetailPixels);
            fleetView.Draw(network, blend, projection, exteriorActive || !windowCamera ? flightCamera : windowCamera,
                overview, inventoryFont, (piloting || gunning) && !sight);
            projectiles.DrawPeers(network);
            traffic.Draw(state.SectorTime, projection);
            displayedContacts.Update(state);
            patrolPresentation.Draw(state, network.IsRemoteClient ? blend : 1f, tickAlpha, mobShieldFade, projection);
            int target = sight || gunning ? state.WeaponTarget : piloting ? state.PilotTarget : 0;
            if (target == 0 && (piloting || gunning) && state.Rails != null)
            {
                for (int i = 0; i < railguns.Length && i < state.Rails.Length; i++)
                {
                    if (state.Rails[i].Armed && state.Rails[i].Target != 0)
                    {
                        int row = state.Contacts.Row(state.Rails[i].Target);
                        if (row != 0) { target = row; break; }
                    }
                }
            }
            dock.Hint(piloting && !sight && !state.Docked && !menu.Open && !inventory.Open && sectorMap?.Open != true &&
                sector.StationAt(state.Position) != null);
            bool hudVisible = !state.Docked && !menu.Open && !inventory.Open && sectorMap?.Open != true;
            string prompt = sight && state.Protected ? "В безопасной зоне оружие отключено" : ConsolePrompt();
            if (piloting && !sight && !state.Docked && sector.GateAt(state.Position) is SectorPoint gate)
                prompt = $"Нажмите <color=#63ECD7>[F]</color> для перехода в «{gate.destinationSector.title}»";
            hintsHud?.Update(hudVisible, prompt, piloting, gunning, sight, tacticalView, minimap != null && minimap.IsMapVisible);
            if ((!network.IsRemoteClient || network.Synced) && state.Weapons != null && state.Revision != syncedWeaponRevision)
                SyncEquippedWeaponsVisuals(state.Weapons, state.Revision);
            bool peerSelected = fleetView.SelectedModel != null;
            var inspected = overview.Inspected;
            if (inspected != null) target = 0;
            overview.Render(state, peerSelected ? 0 : target, piloting || gunning, sight, gunning, displayedContacts, railguns);
            minimap.ShowDefense(state, shipDefense);
            if (!network.IsRemoteClient || network.Synced) minimap.ShowLoot(state, inventoryFont);
            Transform targetModel = peerSelected ? fleetView.SelectedModel : target == 0 ? null : patrolPresentation.Model(target - 1);
            if (peerSelected) target = -1;
            targetIndicator.SetActive(target != 0 && targetModel != null);
            if (target != 0 && targetModel != null)
            {
                Camera viewCam = (!gunning && !sight && !tacticalView && windowCamera != null && windowCamera.enabled)
                    ? windowCamera
                    : flightCamera;
                Quaternion ringRot = viewCam != null
                    ? viewCam.transform.rotation * Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.identity;
                targetIndicator.transform.SetPositionAndRotation(targetModel.position, ringRot);
                targetIndicator.transform.localScale = Vector3.one * (peerSelected ? fleetView.SelectedHull.visualRadius : patrolPresentation.IndicatorScale(target - 1));
            }
            bool expanded = overview.Preview.Expanded;
            overview.Preview.Display(inspected != null ? -2 : target, inspected != null ? overview.StructureModel : targetModel,
                inspected != null ? inspected.Title : peerSelected ? fleetView.SelectedName : overview.ContactName(target), inventoryFont, atStore || inventory.Open || menu.Open || sight || sectorMap?.Open == true);
            if (gunning && expanded != overview.Preview.Expanded)
                minimap.Layout(overview.Preview.Expanded && !sight, sight);
            for (int i = 0; i < leadMarkers.Length; i++)
            {
                ref var mob = ref state.Contacts.Mobs[i];
                ShowLead(leadMarkers[i], mob.Lead, mob.Position, mob.Altitude, state, mob.Id != 0);
            }
            exteriorLayout?.AimWeapons(state, sight, Quaternion.Euler(gunPitch, gunYaw, 0f), ship, Time.deltaTime);
            Vector3 muzzleWorld = exteriorLayout != null && exteriorLayout.turretMount != null
                ? exteriorLayout.turretMount.position
                : ship.TransformPoint(shipVisualCenterLocal + new Vector3(0f, 0.45f, 0.85f));
            projectiles.Draw(state, position, muzzleWorld, ship.forward, ship.right, patrolPresentation, exteriorLayout);
            if (piloting || gunning)
            {
                Vector2 point = new Vector2(position.x, position.z);
                minimap.ShowTarget(point, state, displayedContacts, gunning || sight, gunRange, peerSelected ? overview.PeerPosition : inspected?.position, peerSelected);
                minimap.ShowPatrolMarkers(patrolPresentation, state, gunning || sight);
                bool showRoute = piloting && !state.OrbitActive && !hidePointerRoute;
                minimap.ShowQueue(state, showRoute);
                minimap.ShowRoute(point, showRoute && state.HasDestination ? state.Destination : (Vector2?)null);
            }
            SyncBackdropCamera(exteriorActive ? flightCamera : windowCamera);
            UpdateCrew(blend);
        }

        private void UpdateGunCamera()
        {
            Quaternion aimRot = Quaternion.Euler(gunPitch, gunYaw, 0f);
            if (exteriorLayout != null && exteriorLayout.turretMount != null)
                exteriorLayout.turretMount.rotation = aimRot;
            Vector3 camPos = exteriorLayout != null && exteriorLayout.gunView != null
                ? exteriorLayout.gunView.position
                : ship.TransformPoint(gunViewOffset);
            flightCamera.transform.SetPositionAndRotation(camPos, aimRot);
        }

        private void ShowLead(GameObject marker, Vector2 lead, Vector2 target, float altitude, FlightSnapshot state, bool alive)
        {
            bool visible = alive && sight &&
                (target - state.Position).sqrMagnitude <= gunRange * gunRange;
            marker.SetActive(visible);
            if (visible)
            {
                Quaternion rot = flightCamera != null
                    ? flightCamera.transform.rotation * Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.identity;
                marker.transform.SetPositionAndRotation(new Vector3(lead.x, altitude, lead.y), rot);
            }
        }

        private void UpdateCrew(float blend)
        {
            bool visible = network.HasOther;
            bool justJoined = visible && !otherCrew.gameObject.activeSelf;
            otherCrew.gameObject.SetActive(visible);
            if (!visible)
                return;
            Vector2 point = network.OtherPosition;
            Vector3 position = new Vector3(point.x, 0f, point.y);
            Quaternion rotation = Quaternion.Euler(0f, network.OtherHeading, 0f);
            otherCrew.SetLocalPositionAndRotation(
                Vector3.Lerp(otherCrew.localPosition, position, justJoined ? 1f : blend),
                Quaternion.Slerp(otherCrew.localRotation, rotation, blend));
        }

        private void UpdateWindowView()
        {
            if (windowCamera == null || bridgeInterior == null)
                return;

            Transform eyes = interiorCamera.transform;
            Transform origin = interiorLayout != null && interiorLayout.bridgeOrigin != null
                ? interiorLayout.bridgeOrigin : bridgeInterior;
            Vector3 localEyes = origin.InverseTransformPoint(eyes.position);
            Quaternion localLook = Quaternion.Inverse(origin.rotation) * eyes.rotation;
            Transform anchor = exteriorLayout != null ? exteriorLayout.bridgeAnchor : null;
            windowCamera.transform.SetPositionAndRotation(
                anchor != null ? anchor.TransformPoint(localEyes) : ship.TransformPoint(localEyes + bridgeOffsetOnShip),
                (anchor != null ? anchor.rotation : ship.rotation) * localLook);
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

        private void OnDisable() => SetCursorCaptured(false);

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
                player.transform.localPosition, player.transform.localRotation, pitch, targetOrthoSize, network);
            jumping = true;
            network.LocalCommand = default;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private string ConsolePrompt()
        {
            if (piloting || gunning) return null;
            var near = NearestStation();
            if (near == null) return null;
            if (near == captainConsole) return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять мостик капитана";
            if (near == gunConsole) return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять пульт орудий";
            return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять штурвал";
        }

        private Transform NearestStation()
        {
            Vector3 position = player.transform.position;
            float helmDistance = console != null ? (position - console.position).sqrMagnitude : float.PositiveInfinity;
            float gunDistance = gunConsole != null ? (position - gunConsole.position).sqrMagnitude : float.PositiveInfinity;
            float captainDistance = captainConsole != null ? (position - captainConsole.position).sqrMagnitude : float.PositiveInfinity;
            float nearest = Mathf.Min(Mathf.Min(helmDistance, gunDistance), captainDistance);
            if (nearest > consoleRange * consoleRange)
                return null;
            if (nearest == captainDistance) return captainConsole;
            return helmDistance <= gunDistance ? console : gunConsole;
        }

        private Vector2 BridgePoint(Vector3 worldPosition)
        {
            Vector3 local = bridgeInterior.InverseTransformPoint(worldPosition);
            return new Vector2(local.x, local.z);
        }

        private void SetStation(bool atHelm, bool atGun)
        {
            piloting = atHelm;
            gunning = atGun;
            tacticalView = atHelm && PlayerPrefs.GetInt(TacticalViewKey, 0) != 0;
            SetSight(false);
        }

        private void SetSight(bool enabledSight)
        {
            sight = enabledSight;
            followingPointer = false;
            if (sight)
            {
                cursorReleased = false;
                gunPitch = 9f;
                gunYaw = ship.eulerAngles.y;
            }
            bool active = piloting || gunning;
            flightCamera.orthographic = !sight;
            flightCamera.nearClipPlane = sight ? 0.15f : 0.3f;
            flightCamera.farClipPlane = sight ? sectorFarClip : flightFarClip;
            if (sight)
            {
                flightCamera.fieldOfView = gunFieldOfView;
                UpdateGunCamera();
            }
            else
                flightCamera.transform.rotation = pilotCameraRotation;
            gunReticle.SetActive(sight);
            bool exterior = gunning || sight || (piloting && tacticalView);
            flightCamera.gameObject.SetActive(exterior);
            interiorCamera.gameObject.SetActive(!exterior);
            if (piloting && !sight)
            {
                interiorCamera.transform.SetPositionAndRotation(
                    interiorLayout != null && interiorLayout.pilotView != null
                        ? interiorLayout.pilotView.position : bridgeInterior.TransformPoint(new Vector3(0, 1.65f, 3.35f)),
                    interiorLayout != null && interiorLayout.pilotView != null
                        ? interiorLayout.pilotView.rotation : bridgeInterior.rotation * Quaternion.Euler(pilotLookDown, 0f, 0f));
            }
            else
            {
                interiorCamera.transform.localPosition = new Vector3(0, 1.62f, 0);
                interiorCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            if (windowCamera != null)
                windowCamera.enabled = !exterior;
            UpdateBackdropStack(exterior);
            SyncBackdropCamera(exterior ? flightCamera : windowCamera);
            minimap.Layout((piloting || (gunning && overview.Preview.Expanded)) && !sight, sight);
            minimap.SetMapVisible(active);
            pilotLookRate = Vector2.zero;
            SetCursorCaptured(!cursorReleased && (!active || sight || (piloting && !tacticalView)));
        }

        private void Look(Vector2 delta)
        {
            player.transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            interiorCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void OpenInventoryFromHud()
        {
            if (!ready || inventory == null || inventory.Open || !network.Synced) return;
            restoreCursor = menu.Open ? menuCursorCaptured : cursorCaptured;
            if (menu.Open) menu.Hide();
            inventory.Show(network.Snapshot);
            SetCursorCaptured(false);
            network.LocalCommand = default;
        }

        private void OpenGameMenu()
        {
            menuCursorCaptured = cursorCaptured;
            pilotLookRate = Vector2.zero;
            network.LocalCommand = default;
            SetCursorCaptured(false);
            var s = network.Snapshot;
            menu.Show(hull?.displayName, s.Speed, s.Altitude);
        }

        private void CloseGameMenu()
        {
            menu.Hide();
            SetCursorCaptured(menuCursorCaptured);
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
            SetCursorCaptured(false);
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

        private void SetCursorCaptured(bool captured)
        {
            cursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private static float Axis(bool positive, bool negative) =>
            (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}

