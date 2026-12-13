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
        [SerializeField] private Transform bridgeInterior;
        [SerializeField] private Vector3 bridgeOffsetOnShip = new Vector3(0f, 0f, -3.4f);
        [SerializeField] private CharacterController player;
        [SerializeField] private Transform console;
        [SerializeField] private Transform gunConsole;
        [SerializeField] private Transform shell;
        [SerializeField] private PrototypeMinimap minimap;
        [SerializeField] private PrototypeNetwork network;
        [SerializeField] private Transform otherCrew;
        [SerializeField] private Transform drone;
        [SerializeField] private Transform reserveDrone;
        [SerializeField] private GameObject targetIndicator;
        [SerializeField] private Vector2 dronePatrol = new Vector2(4f, 3f);
        [SerializeField, Min(2f)] private float dronePatrolPeriod = 28f;
        [SerializeField, Min(0.1f)] private float orbitSpeed = 4f;
        [SerializeField] private Vector3 orbitRadii = new Vector3(6f, 10f, 14f);
        [SerializeField, Min(1f)] private float droneClickRadius = 24f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 8f;
        [SerializeField, Min(0.1f)] private float acceleration = 5f;
        [SerializeField, Min(0.1f)] private float braking = 9f;
        [SerializeField, Min(0.1f)] private float turnRate = 130f;
        [SerializeField, Min(0.05f)] private float arrivalRadius = 0.6f;
        [SerializeField, Min(0.1f)] private float walkSpeed = 4f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.15f;
        [SerializeField, Min(0.1f)] private float consoleRange = 2.4f;
        [SerializeField, Min(1)] private int droneHealth = 100;
        [SerializeField, Min(1)] private int shellDamage = 25;
        [SerializeField, Min(1f)] private float gunRange = 16f;
        [SerializeField, Min(0.1f)] private float fireInterval = 1.15f;
        [SerializeField, Range(0f,1f)] private float hitChance = 0.8f;
        [SerializeField, Min(0.1f)] private float shellTravelTime = 0.65f;
        [SerializeField, Min(2f)] private float gunCameraSize = 17f;

        private Vector3 cameraOffset;
        private float pitch;
        private bool piloting;
        private bool gunning;
        private float pilotCameraSize;
        private int displayedShot;
        private int displayedKills;
        private float shellAge;
        private bool cursorCaptured;
        private int hudState = -1;
        private bool hudAutoFire;
        private bool hudAutoRetarget;
        private string networkStatus;

        private void Awake()
        {
            Vector3 position = ship.position;
            var simulation = new ShipSimulation(new Vector2(position.x, position.z), ship.eulerAngles.y,
                maxSpeed, acceleration, braking, turnRate, arrivalRadius);
            var authority = new FlightAuthority(simulation, BridgePoint(console.position),
                consoleRange, minimap.HalfExtent, CreatePatrol(drone), CreatePatrol(reserveDrone));
            authority.SetWeapons(BridgePoint(gunConsole.position), new DroneCombat(
                droneHealth, shellDamage, gunRange, fireInterval, hitChance, shellTravelTime));
            network.Initialize(authority);
            cameraOffset = flightCamera.transform.position - position;
            pilotCameraSize = flightCamera.orthographicSize;
            SetStation(false, false);
            SetCursorCaptured(true);
            RefreshHud();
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
                player.transform.localPosition = new Vector3(1.5f, 0.03f, -2f);
                player.enabled = true;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 axes = Vector2.zero;
            if (keyboard != null)
            {
                if (keyboard.f5Key.wasPressedThisFrame)
                    StartNetwork(true);
                if (keyboard.f6Key.wasPressedThisFrame)
                    StartNetwork(false);
                if (keyboard.f7Key.wasPressedThisFrame)
                    network.StopSession();
                if (keyboard.escapeKey.wasPressedThisFrame && !piloting && !gunning)
                    SetCursorCaptured(false);
                network.LocalPosition = BridgePoint(player.transform.position);
                if (keyboard.eKey.wasPressedThisFrame)
                    InteractWithStation();
                axes = new Vector2(Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
            }

            if (piloting != network.HasLocalSeat || gunning != network.HasLocalGun)
                SetStation(network.HasLocalSeat, network.HasLocalGun);
            network.LocalCommand = piloting ? new PilotCommand(axes.y, axes.x) : default;
            if (piloting)
            {
                UpdatePilotControls(keyboard, mouse);
            }
            else if (gunning)
            {
                UpdateGunnerControls(keyboard, mouse);
            }
            else if (cursorCaptured)
            {
                if (mouse != null)
                    Look(mouse.delta.ReadValue() * lookSensitivity);
                Vector3 move = player.transform.right * axes.x + player.transform.forward * axes.y;
                player.SimpleMove(Vector3.ClampMagnitude(move, 1f) * walkSpeed);
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorCaptured(true);
            }

            network.LocalPosition = BridgePoint(player.transform.position);
            network.LocalHeading = player.transform.localEulerAngles.y;
            RefreshHud();
        }

        private void InteractWithStation()
        {
            if (piloting || gunning)
                network.RequestSeat(true);
            else if (NearestStation() == gunConsole)
                network.RequestGun();
            else if (NearestStation() == console)
                network.RequestSeat(false);
        }

        private void UpdateGunnerControls(Keyboard keyboard, Mouse mouse)
        {
            var state = network.Snapshot;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                network.SetWeaponLock((byte)((state.WeaponTarget + 1) % 3));
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 cursor = mouse.position.ReadValue();
                byte target = minimap.TryGetWorldPoint(cursor, out _) ? minimap.DroneAt(cursor) : DroneOnScreen(cursor);
                if (target != 0)
                    network.SetWeaponLock(target);
            }
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                network.SetAutoFire(!state.AutoFire);
            if (keyboard != null && keyboard.tKey.wasPressedThisFrame)
                network.SetAutoRetarget(!state.GunAutoRetarget);
        }

        private byte DroneOnScreen(Vector2 cursor)
        {
            Vector3 first = flightCamera.WorldToScreenPoint(drone.position);
            Vector3 second = flightCamera.WorldToScreenPoint(reserveDrone.position);
            float firstDistance = first.z > 0f ? ((Vector2)first - cursor).sqrMagnitude : float.MaxValue;
            float secondDistance = second.z > 0f ? ((Vector2)second - cursor).sqrMagnitude : float.MaxValue;
            if (Mathf.Min(firstDistance, secondDistance) > droneClickRadius * droneClickRadius)
                return 0;
            return firstDistance <= secondDistance ? (byte)1 : (byte)2;
        }

        private void UpdatePilotControls(Keyboard keyboard, Mouse mouse)
        {
            var state = network.Snapshot;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 cursor = mouse.position.ReadValue();
                if (minimap.TryGetWorldPoint(cursor, out Vector2 point))
                {
                    byte target = minimap.DroneAt(cursor);
                    if (target != 0)
                        network.SelectTarget(target);
                    else
                        network.SetDestination(point);
                }
                else
                {
                    byte target = DroneOnScreen(cursor);
                    if (target != 0)
                        network.SelectTarget(target);
                }
            }

            if (keyboard == null)
                return;
            if (keyboard.tKey.wasPressedThisFrame)
                network.SetAutoRetarget(!state.PilotAutoRetarget);
            if (keyboard.rKey.wasPressedThisFrame)
                network.ResumeRoute();
            if (keyboard.tabKey.wasPressedThisFrame)
                network.SelectTarget((byte)((state.PilotTarget + 1) % 3));
            if (keyboard.oKey.wasPressedThisFrame)
                network.SetOrbit(!state.OrbitActive);
            if (keyboard.digit1Key.wasPressedThisFrame)
                network.SetOrbitPreset(0);
            else if (keyboard.digit2Key.wasPressedThisFrame)
                network.SetOrbitPreset(1);
            else if (keyboard.digit3Key.wasPressedThisFrame)
                network.SetOrbitPreset(2);
        }

        private void FixedUpdate() => network.Tick(Time.fixedDeltaTime);

        private void LateUpdate()
        {
            var state = network.Snapshot;
            Vector3 position = new Vector3(state.Position.x, 0f, state.Position.y);
            Quaternion rotation = Quaternion.Euler(0f, state.Heading, 0f);
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            if (network.IsRemoteClient)
            {
                position = Vector3.Lerp(ship.position, position, blend);
                rotation = Quaternion.Slerp(ship.rotation, rotation, blend);
            }
            ship.SetPositionAndRotation(position, rotation);
            flightCamera.transform.position = ship.position + cameraOffset;
            float droneBlend = network.IsRemoteClient && displayedKills == state.DronesDestroyed ? blend : 1f;
            displayedKills = state.DronesDestroyed;
            MoveDrone(drone, state.DronePosition, droneBlend);
            MoveDrone(reserveDrone, state.ReserveDronePosition, droneBlend);
            drone.gameObject.SetActive(state.DroneHealth > 0);
            byte target = piloting ? state.PilotTarget : gunning ? state.WeaponTarget : (byte)0;
            Transform targetModel = target == 2 ? reserveDrone : drone;
            if (target != 0 && targetIndicator.transform.parent != targetModel)
                targetIndicator.transform.SetParent(targetModel, false);
            targetIndicator.SetActive(target != 0);
            UpdateShell(state);
            if (piloting || gunning)
            {
                Vector2 point = new Vector2(position.x, position.z);
                minimap.ShowTarget(point, new Vector2(drone.position.x, drone.position.z),
                    new Vector2(reserveDrone.position.x, reserveDrone.position.z), state, gunning, gunRange);
                minimap.ShowRoute(point,
                    piloting && state.HasDestination && !state.OrbitActive ? state.Destination : (Vector2?)null);
            }
            else
                UpdateWindowView();
            UpdateCrew(blend);
        }

        private static void MoveDrone(Transform model, Vector2 point, float blend)
        {
            var position = new Vector3(point.x, model.position.y, point.y);
            model.position = Vector3.Lerp(model.position, position, blend);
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
            Vector3 localEyes = bridgeInterior.InverseTransformPoint(eyes.position);
            Quaternion localLook = Quaternion.Inverse(bridgeInterior.rotation) * eyes.rotation;
            windowCamera.transform.SetPositionAndRotation(
                ship.TransformPoint(localEyes + bridgeOffsetOnShip), ship.rotation * localLook);
        }

        private void OnDisable() => SetCursorCaptured(false);

        private Transform NearestStation()
        {
            Vector3 position = player.transform.position;
            float helmDistance = (position - console.position).sqrMagnitude;
            float gunDistance = (position - gunConsole.position).sqrMagnitude;
            if (Mathf.Min(helmDistance, gunDistance) > consoleRange * consoleRange)
                return null;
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
            bool active = piloting || gunning;
            flightCamera.orthographicSize = gunning ? gunCameraSize : pilotCameraSize;
            flightCamera.gameObject.SetActive(active);
            interiorCamera.gameObject.SetActive(!active);
            if (windowCamera != null)
                windowCamera.enabled = !active;
            minimap.SetMapVisible(active);
            SetCursorCaptured(!active);
        }

        private void Look(Vector2 delta)
        {
            player.transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            interiorCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void RefreshHud()
        {
            var shipState = network.Snapshot;
            Transform station = NearestStation();
            bool near = station == console;
            int state = gunning ? 11 : !piloting && station == gunConsole
                ? (shipState.Gunner == FlightAuthority.NoPilot ? 12 : 13)
                : shipState.OrbitActive ? (piloting ? 8 : near && !network.SeatOccupied ? 9 : 10)
                : piloting ? (shipState.RouteActive ? 3 : shipState.HasDestination ? 4 : 2)
                : near ? (network.SeatOccupied ? 7 : shipState.RouteActive ? 5 : 1)
                : shipState.RouteActive ? 6 : 0;
            bool autoRetarget = piloting ? shipState.PilotAutoRetarget : gunning && shipState.GunAutoRetarget;
            if (state == hudState && networkStatus == network.Status && hudAutoFire == shipState.AutoFire &&
                hudAutoRetarget == autoRetarget)
                return;

            hudState = state;
            hudAutoFire = shipState.AutoFire;
            hudAutoRetarget = autoRetarget;
            networkStatus = network.Status;
            string controls = state switch
            {
                1 => "E  Pilot seat",
                2 => "WASD  Fly    |    Click map  Set course    |    E  Leave seat",
                3 => "Autopilot active    |    WASD  Take over    |    E  Leave seat",
                4 => "Course paused    |    R  Resume    |    Click map  New course    |    E  Leave seat",
                5 => "E  Pilot seat    |    Autopilot active",
                6 => "WASD  Walk    |    Autopilot active",
                7 => "Pilot seat occupied",
                8 => "Orbit active    |    WASD  Take over    |    E  Leave seat",
                9 => "E  Pilot seat    |    Orbit active",
                10 => "Orbit active",
                11 => "Weapons    |    Tab or click  Lock    |    Space  Auto-fire    |    E  Leave seat",
                12 => "E  Weapons station",
                13 => "Weapons station occupied",
                _ => "WASD  Walk    |    Mouse  Look    |    Esc  Release cursor"
            };
            if (!piloting && !gunning && shipState.AutoFire)
                controls += "    |    Auto-fire";
            string shortcuts = piloting || gunning
                ? (autoRetarget ? "T  Auto-target ON" : "T  Auto-target OFF")
                : "F5 Host    F6 Join    F7 Leave";
            minimap.SetControls(controls + "\n" + networkStatus + "    |    " + shortcuts);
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
