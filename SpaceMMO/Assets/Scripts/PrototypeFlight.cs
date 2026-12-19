using UnityEngine;
using UnityEngine.InputSystem;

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
        private bool ownsShipDefense;
        [SerializeField, Min(1)] private int shellDamage = 25;
        [SerializeField, Min(1f)] private float gunRange = 16f;
        [SerializeField, Min(0.1f)] private float fireInterval = 1.15f;
        [SerializeField, Min(0.1f)] private float shellTravelTime = 0.65f;
        [SerializeField, Range(40f, 100f)] private float gunFieldOfView = 72f;
        [SerializeField] private Vector3 gunViewOffset = new Vector3(0f, 2.1f, 0.6f);
        [SerializeField] private GameObject gunReticle;

        private Vector3 cameraOffset;
        private float pitch;
        private bool piloting;
        private bool gunning;
        private bool sight;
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
        private readonly Transform[] railShells = new Transform[DroneCombat.ProjectileCount];
        private readonly float[] railAges = new float[DroneCombat.ProjectileCount];
        private readonly int[] lastShots = new int[DroneCombat.ProjectileCount];
        [SerializeField] private RailgunConfig droneGun;
        [SerializeField, Min(0)] private float alertRange = 9f;
        [SerializeField] private Material incomingMaterial;
        private int respawns;
        private int displayedShot;
        private int displayedKills;
        private float shellAge;
        private bool cursorCaptured;
        private GameObject firstLeadMarker;
        private GameObject secondLeadMarker;
        [SerializeField] private CargoConfig cargoConfig;
        [SerializeField] private Texture2D railIcon, driveIcon, boosterIcon, shieldIcon;
        [SerializeField] private TMPro.TMP_FontAsset inventoryFont;
        [SerializeField] private Transform berth;
        [SerializeField, Min(1)] private float dockRadius = 3;
        [SerializeField] private DefenseConfig escortDefense, heavyDefense;
        [SerializeField, Min(15f)] private float safeRadius = 19f;
        private readonly Vector2[] patrolCenters =
        {
            new Vector2(-3,14), new Vector2(63,22), new Vector2(26,-28),
            new Vector2(-70,-32), new Vector2(94,-60), new Vector2(-96,69),
            new Vector2(155,76), new Vector2(-162,-78), new Vector2(163,-94)
        };
        private DefenseConfig[] patrolTypes;
        private int displayedPatrol = -1;
        private PatrolPresentation patrolPresentation;
        private float flightFarClip, sectorFarClip;
        private SectorTraffic traffic;
        private Vector2 portPosition;
        [SerializeField] private Vector2 sectorSize = new Vector2(420f, 270f);
        private SectorMap sectorMap;
        private bool atStore;
        private CargoPanel inventory;
        private bool restoreCursor;
        private bool cursorReleased;
        private bool menuCursorCaptured;
        private GameMenu menu;

        private RailgunConfig[] ResolveStartingWeapons()
        {
            var resolved = new RailgunConfig[DroneCombat.SlotCount];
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

        private void ApplyHullPrefabs()
        {
            if (hull.hullModel != null)
            {
                Transform previous = ship;
                ship = Instantiate(hull.hullModel, previous.position, previous.rotation, previous.parent).transform;
                exteriorLayout = ship.GetComponent<ShipExteriorLayout>();
                if (windowCamera != null && windowCamera.transform.IsChildOf(previous))
                    windowCamera.transform.SetParent(ship, true);
                previous.gameObject.SetActive(false);
            }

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

        private Vector2 StationPoint(Transform station) => station != null
            ? BridgePoint(station.position)
            : new Vector2(float.PositiveInfinity, float.PositiveInfinity);

        private void Awake()
        {
            if (hull == null)
            {
                Debug.LogError("PrototypeFlight: не назначен корпус корабля (HullDefinition).", this);
                enabled = false;
                return;
            }
            ApplyHullPrefabs();
            if (hull.startingWeapons != null && hull.startingWeapons.Length > 0)
                startingWeapons = hull.startingWeapons;
            railguns = ResolveStartingWeapons();
            var startingEquipment = shipDefense;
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
            ownsShipDefense = true;
            Vector3 position = ship.position;
            var simulation = new ShipSimulation(new Vector2(position.x, position.z), ship.eulerAngles.y,
                hull.maxSpeed, hull.acceleration, hull.braking, hull.turnRate, hull.arrivalRadius,
                hull.pilotPitchLimit, hull.pilotBank);
            var firstPatrol = CreatePatrol(drone);
            var secondPatrol = CreatePatrol(reserveDrone);
            var authority = new FlightAuthority(simulation, StationPoint(console),
                consoleRange, sectorSize * .5f, firstPatrol, secondPatrol);
            authority.CaptainConsole = StationPoint(captainConsole);
            authority.SetWeapons(StationPoint(gunConsole), new DroneCombat(
                shipDefense, shellDamage, gunRange, fireInterval, shellTravelTime, railguns, droneGun, alertRange));
            for (int i = 0; i < railShells.Length; i++)
            {
                railShells[i] = Instantiate(shell);
                if (i >= DroneCombat.SlotCount)
                    railShells[i].GetComponent<Renderer>().sharedMaterial = incomingMaterial;
            }
            portPosition = new Vector2(berth.position.x, berth.position.z);
            authority.SetPort(portPosition, dockRadius);
            patrolTypes = new[] { droneDefense, droneDefense, droneDefense, escortDefense, escortDefense,
                escortDefense, heavyDefense, heavyDefense, heavyDefense };
            if (startingMob != null && startingMobPoint != null && startingMob.prefab != null)
            {
                startingDefense = Instantiate(droneDefense);
                startingDefense.armor = startingMob.armor;
                startingDefense.shield = startingMob.shield;
                startingDefense.rechargeDelay = startingMob.rechargeDelay;
                startingDefense.rechargePerSecond = startingMob.rechargePerSecond;
                overview.SetStartingContact(startingMob.displayName, inventoryFont, startingDefense);
            }
            var startOrbit = startingDefense != null ? CreatePatrol(startingMobPoint) : null;
            authority.ConfigureSector(patrolCenters, patrolTypes, safeRadius, droneRespawnDelay,
                startOrbit, startingDefense, startingDefense != null ? startingMob : null);
            patrolPresentation = new PatrolPresentation(transform, drone, reserveDrone, targetIndicator.transform,
                firstPatrol, secondPatrol, patrolCenters);
            flightFarClip = flightCamera.farClipPlane;
            sectorFarClip = Mathf.Max(flightFarClip, sectorSize.magnitude);
            if (windowCamera != null)
                windowCamera.farClipPlane = Mathf.Max(windowCamera.farClipPlane, sectorFarClip);
            traffic = new SectorTraffic(ship, drone, shell, incomingMaterial);
            if (startOrbit != null)
            {
                patrolPresentation.ReplaceFirst(startingMob.prefab, startOrbit);
                drone = patrolPresentation.First(0);
            }
            minimap.SetPort(portPosition, inventoryFont, dockRadius);
            minimap.InitializePatrolMarkers(patrolPresentation.Count);
            cargoConfig = Instantiate(cargoConfig);
            cargoConfig.ConfigureHold(hull.cargoCapacity);
            authority.Cargo = new ShipCargo(cargoConfig);
            authority.Yard = cargoConfig;
            authority.GeneratorSlots = Mathf.Clamp(hull.generalSlots, 0, byte.MaxValue);
            inventory = new CargoPanel(transform, cargoConfig, hull, railguns, startingWeapons,
                ship, railIcon, driveIcon, boosterIcon, shieldIcon, inventoryFont, authority.GeneratorSlots);
            inventory.ServiceRequested += network.Service;
            inventory.GeneratorRequested += network.ChangeGenerator;
            inventory.MoveRequested += network.MoveCargo;
            inventory.BuyRequested += network.BuyScrap;
            inventory.SellRequested += network.SellScrap;
            inventory.DepartRequested += network.ToggleDock;
            network.Initialize(authority);
            menu = new GameMenu(transform, inventoryFont, () => StartNetwork(true), () => StartNetwork(false),
                network.StopSession, QuitGame);
            cameraOffset = flightCamera.transform.position - position;
            pilotCameraRotation = flightCamera.transform.rotation;
            targetIndicator.layer = LayerMask.NameToLayer("UI");
            firstLeadMarker = CreateLeadMarker("Drone Lead");
            secondLeadMarker = CreateLeadMarker("Second Drone Lead");
            SetStation(false, false);
            SetCursorCaptured(true);
        }

        private GameObject CreateLeadMarker(string markerName)
        {
            var marker = Instantiate(targetIndicator, transform);
            marker.name = markerName;
            marker.transform.localScale = Vector3.one * 0.30f;
            marker.SetActive(false);
            return marker;
        }

        private DroneOrbit CreatePatrol(Transform model) =>
            new DroneOrbit(new Vector2(model.position.x, model.position.z), dronePatrol,
                dronePatrolPeriod, orbitSpeed, orbitRadii);

        private void Start()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-spaceHost") >= 0)
                StartNetwork(true);
            else if (System.Array.IndexOf(args, "-spaceClient") >= 0)
                StartNetwork(false);
        }

        private void StartNetwork(bool host)
        {
            if (network.StartSession(host) && !host)
            {
                player.enabled = false;
                if (interiorLayout != null)
                    SetInteriorSpawn(interiorLayout.guestSpawn != null ? interiorLayout.guestSpawn : interiorLayout.playerSpawn);
                else
                    player.transform.localPosition = new Vector3(1.5f, 0.03f, -2f);
                player.enabled = true;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse?.leftButton.isPressed != true || mouse.leftButton.wasPressedThisFrame)
                followingPointer = false;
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
            if (escape && !inventory.Open && sectorMap?.Open != true)
            {
                OpenGameMenu();
                return;
            }
            bool mapKey = keyboard?.mKey.wasPressedThisFrame == true;
            if (mapKey && !inventory.Open && sectorMap == null)
                sectorMap = new SectorMap(inventoryFont, sectorSize, portPosition, dockRadius, safeRadius, patrolCenters);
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
                if (helm && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                    sectorMap.TryDestination(mouse.position.ReadValue(), out Vector2 destination))
                {
                    hidePointerRoute = false;
                    network.SetDestination(destination, keyboard?.shiftKey.isPressed == true);
                }
                sectorMap.Draw(network.Snapshot, helm);
                return;
            }
            bool canTrade = network.HasLocalSeat && network.Snapshot.Docked;
            bool arrived = canTrade && !atStore;
            if (atStore != canTrade)
            {
                atStore = canTrade;
                inventory.SetDocked(canTrade);
                if (!canTrade && inventory.Open)
                {
                    inventory.Hide();
                    SetCursorCaptured(restoreCursor);
                }
            }
            bool inventoryKey = keyboard != null && keyboard.iKey.wasPressedThisFrame;
            bool marketKey = canTrade && keyboard != null && keyboard.kKey.wasPressedThisFrame;
            if (arrived || (inventoryKey && (!inventory.Open || inventory.Trading)) ||
                (marketKey && (!inventory.Open || !inventory.Trading)))
            {
                if (!inventory.Open) restoreCursor = cursorCaptured;
                inventory.Show(network.Snapshot, arrived || marketKey);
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
                if (inventoryKey || marketKey || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame && inventory.CloseHit(mouse.position.ReadValue())))
                {
                    inventory.Hide();
                    SetCursorCaptured(restoreCursor);
                }
                return;
            }
            Vector2 axes = Vector2.zero;
            if (keyboard != null)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    cursorReleased = !cursorReleased;
                    SetCursorCaptured(!cursorReleased && (piloting || sight || !gunning));
                    pilotLookRate = Vector2.zero;
                }
                network.LocalPosition = BridgePoint(player.transform.position);
                if (keyboard.eKey.wasPressedThisFrame)
                    InteractWithStation();
                axes = new Vector2(Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
            }

            if (piloting != network.HasLocalSeat || gunning != network.HasLocalGun)
                SetStation(network.HasLocalSeat, network.HasLocalGun);
            var snapshot = network.Snapshot;
            bool canFire = gunning || (piloting && snapshot.Gunner == FlightAuthority.NoPilot);
            if (sight && !canFire)
                SetSight(false);
            if (canFire && keyboard != null && keyboard.gKey.wasPressedThisFrame)
                SetSight(!sight);
            if (keyboard?.vKey.wasPressedThisFrame == true)
            {
                if (piloting)
                {
                    if (!sight) tacticalView = !tacticalView;
                    SetSight(false);
                }
                else if (gunning)
                    SetSight(!sight);
                return;
            }

            bool navigating = piloting && !sight;
            bool usePointer = navigating && (tacticalView || cursorReleased || keyboard?.leftAltKey.isPressed == true ||
                keyboard?.rightAltKey.isPressed == true || keyboard?.shiftKey.isPressed == true);
            network.LocalCommand = navigating ? ReadPilotCommand(axes, mouse, usePointer, snapshot.Docked) : default;
            if (sight)
                UpdateGunnerControls(keyboard, cursorCaptured ? mouse : null);
            else if (piloting || gunning)
            {
                UpdatePilotControls(keyboard, !navigating || usePointer ? mouse : null);
            }
            else if (cursorCaptured)
            {
                if (mouse != null)
                    Look(mouse.delta.ReadValue() * lookSensitivity);
                Vector3 move = player.transform.right * axes.x + player.transform.forward * axes.y;
                player.SimpleMove(Vector3.ClampMagnitude(move, 1f) * walkSpeed);
            }

            network.LocalPosition = BridgePoint(player.transform.position);
            network.LocalHeading = player.transform.localEulerAngles.y;
        }

        private PilotCommand ReadPilotCommand(Vector2 axes, Mouse mouse, bool usePointer, bool docked)
        {
            bool capture = !usePointer;
            bool captureChanged = cursorCaptured != capture;
            if (captureChanged)
                SetCursorCaptured(capture);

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
            return new PilotCommand(axes.y, pilotLookRate.x, axes.x, pilotLookRate.y);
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

        private void UpdateGunnerControls(Keyboard keyboard, Mouse mouse)
        {
            var state = network.Snapshot;
            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue() * lookSensitivity;
                gunYaw = Mathf.Repeat(gunYaw + look.x, 360f);
                gunPitch = Mathf.Clamp(gunPitch - look.y, -40f, 70f);
                UpdateGunCamera();
            }
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                network.SetWeaponLock(NextContact(state, state.WeaponTarget));
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var ray = flightCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
                {
                    Vector3 aim = ray.GetPoint(distance);
                    network.FireManual(new Vector2(aim.x, aim.z));
                }
                else
                {
                    Vector3 aim = ray.GetPoint(gunRange);
                    network.FireManual(new Vector2(aim.x, aim.z));
                }
            }
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                network.SetAutoFire(!state.AutoFire);
            if (gunning && keyboard != null && keyboard.tKey.wasPressedThisFrame)
                network.SetAutoRetarget(!state.GunAutoRetarget);
        }

        private byte DroneOnScreen(Vector2 cursor)
        {
            Camera view = piloting && !sight && !tacticalView ? windowCamera : flightCamera;
            Vector3 first = view.WorldToScreenPoint(drone.position);
            Vector3 second = view.WorldToScreenPoint(reserveDrone.position);
            float firstDistance = drone.gameObject.activeSelf && first.z > 0f ? ((Vector2)first - cursor).sqrMagnitude : float.MaxValue;
            float secondDistance = reserveDrone.gameObject.activeSelf && second.z > 0f ? ((Vector2)second - cursor).sqrMagnitude : float.MaxValue;
            if (Mathf.Min(firstDistance, secondDistance) > droneClickRadius * droneClickRadius)
                return 0;
            return firstDistance <= secondDistance ? (byte)1 : (byte)2;
        }

        private void UpdatePilotControls(Keyboard keyboard, Mouse mouse)
        {
            var state = network.Snapshot;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f && !overview.Preview.Contains(mouse.position.ReadValue()))
                    minimap.Zoom(mouse.position.ReadValue(), wheel);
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
                if (overview.Preview.Contains(cursor))
                    return;
                int slot = overview.PickRail(cursor);
                if (slot >= 0)
                {
                    network.ToggleRail(slot);
                    return;
                }
                byte contact = overview.Pick(cursor);
                if (contact != 0)
                    SelectContact(contact);
                else if (overview.OnFireButton(cursor))
                    ToggleFire(state);
                else if (minimap.TryGetWorldPoint(cursor, out Vector2 point))
                {
                    bool append = piloting && keyboard?.shiftKey.isPressed == true;
                    byte target = append || (piloting && tacticalView) ? (byte)0 : minimap.DroneAt(cursor);
                    if (target != 0)
                        SelectContact(target);
                    else if (piloting)
                    {
                        hidePointerRoute = false;
                        network.SetDestination(point, append);
                    }
                }
                else
                {
                    byte target = DroneOnScreen(cursor);
                    if (target != 0)
                        SelectContact(target);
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
                    if (!overview.Preview.Contains(cursor) && overview.PickRail(cursor) < 0 &&
                        overview.Pick(cursor) == 0 && !overview.OnFireButton(cursor) &&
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
                SelectContact(NextContact(state, gunning ? state.WeaponTarget : state.PilotTarget));
            if (!piloting)
                return;
            if (keyboard.bKey.wasPressedThisFrame)
                network.ToggleDock();

            if (keyboard.rKey.wasPressedThisFrame)
                network.ResumeRoute();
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

        private static byte NextContact(FlightSnapshot state, byte selected)
        {
            if (state.DroneHealth <= 0)
                return state.ReserveDroneHealth > 0 ? (byte)2 : (byte)0;
            if (state.ReserveDroneHealth <= 0)
                return 1;

            float firstDistance = (state.DronePosition - state.Position).sqrMagnitude;
            float secondDistance = (state.ReserveDronePosition - state.Position).sqrMagnitude;
            byte closest = firstDistance <= secondDistance ? (byte)1 : (byte)2;
            return selected == closest ? (byte)(3 - closest) : closest;
        }

        private void SelectContact(byte target)
        {
            if (gunning)
                network.SetWeaponLock(target);
            else
                network.SelectTarget(target);
        }

        private void ToggleFire(FlightSnapshot state)
        {
            if (!gunning && state.Gunner != FlightAuthority.NoPilot)
                return;
            network.SetAutoFire(!state.AutoFire);
        }

        private void FixedUpdate() => network.Tick(Time.fixedDeltaTime);

        private void LateUpdate()
        {
            var state = network.Snapshot;
            Vector3 position = new Vector3(state.Position.x, 0f, state.Position.y);
            Quaternion rotation = Quaternion.Euler(0f, state.Heading, 0f) * Quaternion.Euler(state.Pitch, 0f, state.Bank);
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            if (respawns != state.Respawns)
            {
                respawns = state.Respawns;
                blend = 1f;
                overview.ClearTargets();
            }
            if (network.IsRemoteClient || (tacticalView && !sight))
            {
                position = Vector3.Lerp(ship.position, position, blend);
                rotation = Quaternion.Slerp(ship.rotation, rotation, blend);
            }
            ship.SetPositionAndRotation(position, rotation);
            if (sight)
                UpdateGunCamera();
            else
                flightCamera.transform.position = ship.position + cameraOffset;
            traffic.Draw(state.SectorTime);
            bool changed = displayedPatrol != state.Patrol;
            if (changed)
            {
                displayedPatrol = state.Patrol;
                overview.ClearTargets();
                drone = patrolPresentation.First(state.Patrol);
                reserveDrone = patrolPresentation.Second(state.Patrol);
            }
            float droneBlend = !changed && network.IsRemoteClient && displayedKills == state.DronesDestroyed ? blend : 1f;
            displayedKills = state.DronesDestroyed;
            float patrolBlend = network.IsRemoteClient ? blend : 1f;
            patrolPresentation.Draw(state, droneBlend, patrolBlend);
            byte target = sight || gunning ? state.WeaponTarget : piloting ? state.PilotTarget : (byte)0;
            overview.Render(state, target, piloting || gunning, sight, gunning, patrolTypes[state.Patrol], railguns);
            minimap.ShowDefense(state, shipDefense);
            if (!network.IsRemoteClient || network.HasOther) minimap.ShowLoot(state, inventoryFont);
            Transform targetModel = target == 2 ? reserveDrone : drone;
            if (target != 0 && targetIndicator.transform.parent != targetModel)
                targetIndicator.transform.SetParent(targetModel, false);
            targetIndicator.SetActive(target != 0);
            bool expanded = overview.Preview.Expanded;
            overview.Preview.Display(target, targetModel, overview.ContactName(target), inventoryFont, inventory.Open || menu.Open || sight || sectorMap?.Open == true);
            if (gunning && expanded != overview.Preview.Expanded)
                minimap.Layout(overview.Preview.Expanded && !sight, sight);
            ShowLead(firstLeadMarker, state.DroneLead, state.DronePosition, state, state.DroneHealth > 0);
            ShowLead(secondLeadMarker, state.ReserveLead, state.ReserveDronePosition, state, state.ReserveDroneHealth > 0);
            UpdateShell(state);
            for (int i = 0; i < railShells.Length; i++)
            {
                var rail = state.Rails[i];
                float age = lastShots[i] == rail.Sequence ? Mathf.Max(rail.Age, railAges[i] + Time.deltaTime) : rail.Age;
                lastShots[i] = rail.Sequence;
                railAges[i] = age;
                bool incoming = i >= DroneCombat.SlotCount;
                var gunConfig = incoming ? droneGun : railguns[i];
                if (startingDefense != null && state.Patrol == 0 && i == DroneCombat.SlotCount)
                    gunConfig = startingMob.PrimaryGun;
                float travel = gunConfig != null ? gunConfig.travel : 0f;
                bool visible = rail.Sequence > 0 && age < travel;
                var projectile = railShells[i];
                projectile.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                float progress = age / travel;
                if (incoming && rail.Target != 0)
                    rail.End = new Vector2(position.x, position.z);
                Vector2 point = Vector2.Lerp(rail.Origin, rail.End, progress);
                Vector2 direction = rail.End - rail.Origin;
                projectile.SetPositionAndRotation(new Vector3(point.x, Mathf.Lerp(1.2f, .25f, incoming ? 1f - progress : progress), point.y),
                    Quaternion.Euler(0, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 0));
            }
            if (piloting || gunning)
            {
                Vector2 point = new Vector2(position.x, position.z);
                minimap.ShowTarget(point, new Vector2(drone.position.x, drone.position.z),
                    new Vector2(reserveDrone.position.x, reserveDrone.position.z), state, gunning || sight, gunRange);
                minimap.ShowPatrolMarkers(patrolPresentation, state, gunning || sight);
                bool showRoute = piloting && !state.OrbitActive && !hidePointerRoute;
                minimap.ShowQueue(state, showRoute);
                minimap.ShowRoute(point, showRoute && state.HasDestination ? state.Destination : (Vector2?)null);
            }
            if (!gunning && !sight && !tacticalView)
                UpdateWindowView();
            UpdateCrew(blend);
        }

        private void UpdateGunCamera() =>
            flightCamera.transform.SetPositionAndRotation(
                exteriorLayout != null && exteriorLayout.gunView != null ? exteriorLayout.gunView.position : ship.TransformPoint(gunViewOffset),
                Quaternion.Euler(gunPitch, gunYaw, 0f));

        private void ShowLead(GameObject marker, Vector2 lead, Vector2 target, FlightSnapshot state, bool alive)
        {
            bool visible = alive && sight &&
                (target - state.Position).sqrMagnitude <= gunRange * gunRange;
            marker.SetActive(visible);
            if (visible)
                marker.transform.position = new Vector3(lead.x, 0.03f, lead.y);
        }

        private void UpdateShell(FlightSnapshot state)
        {
            if (displayedShot != state.ShotId)
            {
                displayedShot = state.ShotId;
                shellAge = state.ShotAge;
            }
            else
                shellAge = Mathf.Max(state.ShotAge, shellAge + Time.deltaTime);

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime;
            shell.gameObject.SetActive(visible);
            if (!visible)
                return;
            float progress = shellAge / state.ShotFlightTime;
            Vector2 point = Vector2.Lerp(state.ShotOrigin, state.ShotEnd, progress);
            Vector2 direction = state.ShotEnd - state.ShotOrigin;
            shell.SetPositionAndRotation(new Vector3(point.x, Mathf.Lerp(1.3f, 0.25f, progress), point.y),
                Quaternion.Euler(0, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 0));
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
            if (startingDefense != null) Destroy(startingDefense);
            if (ownsShipDefense && shipDefense != null)
                Destroy(shipDefense);
            if (inventory != null) Destroy(cargoConfig);
            inventory?.Dispose();
            sectorMap?.Dispose();
            traffic?.Dispose();
            patrolPresentation?.Dispose();
        }

        private void OnDisable() => SetCursorCaptured(false);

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
            tacticalView = false;
            SetSight(false);
        }

        private void SetSight(bool enabledSight)
        {
            sight = enabledSight;
            followingPointer = false;
            if (sight)
            {
                gunPitch = 9f;
                gunYaw = ship.eulerAngles.y;
            }
            bool active = piloting || gunning;
            flightCamera.orthographic = !sight;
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

        private void OpenGameMenu()
        {
            menuCursorCaptured = cursorCaptured;
            pilotLookRate = Vector2.zero;
            network.LocalCommand = default;
            SetCursorCaptured(false);
            menu.Show();
        }

        private void CloseGameMenu()
        {
            menu.Hide();
            SetCursorCaptured(menuCursorCaptured);
        }

        private void QuitGame()
        {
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
