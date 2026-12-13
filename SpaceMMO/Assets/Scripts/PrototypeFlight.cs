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
        [SerializeField] private PrototypeMinimap minimap;
        [SerializeField] private PrototypeNetwork network;
        [SerializeField] private Transform otherCrew;
        [SerializeField, Min(0.1f)] private float maxSpeed = 8f;
        [SerializeField, Min(0.1f)] private float acceleration = 5f;
        [SerializeField, Min(0.1f)] private float braking = 9f;
        [SerializeField, Min(0.1f)] private float turnRate = 130f;
        [SerializeField, Min(0.05f)] private float arrivalRadius = 0.6f;
        [SerializeField, Min(0.1f)] private float walkSpeed = 4f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.15f;
        [SerializeField, Min(0.1f)] private float consoleRange = 2.4f;

        private Vector3 cameraOffset;
        private float pitch;
        private bool piloting;
        private bool cursorCaptured;
        private int hudState = -1;
        private string networkStatus;

        private void Awake()
        {
            Vector3 position = ship.position;
            var simulation = new ShipSimulation(new Vector2(position.x, position.z), ship.eulerAngles.y,
                maxSpeed, acceleration, braking, turnRate, arrivalRadius);
            network.Initialize(new FlightAuthority(simulation, BridgePoint(console.position),
                consoleRange, minimap.HalfExtent));
            cameraOffset = flightCamera.transform.position - position;
            SetPiloting(false);
            SetCursorCaptured(true);
            RefreshHud();
        }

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
                if (keyboard.escapeKey.wasPressedThisFrame && !piloting)
                    SetCursorCaptured(false);
                network.LocalPosition = BridgePoint(player.transform.position);
                if (keyboard.eKey.wasPressedThisFrame && (piloting || NearConsole()))
                    network.RequestSeat(piloting);
                axes = new Vector2(Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
            }

            if (piloting != network.HasLocalSeat)
                SetPiloting(network.HasLocalSeat);
            network.LocalCommand = piloting ? new PilotCommand(axes.y, axes.x) : default;
            if (piloting)
            {
                if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                    minimap.TryGetWorldPoint(mouse.position.ReadValue(), out Vector2 point))
                    network.SetDestination(point);
                if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                    network.ResumeRoute();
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
            if (piloting)
                minimap.ShowRoute(new Vector2(position.x, position.z),
                    state.HasDestination ? state.Destination : (Vector2?)null);
            else
                UpdateWindowView();
            UpdateCrew(blend);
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

        private bool NearConsole() =>
            (player.transform.position - console.position).sqrMagnitude <= consoleRange * consoleRange;

        private Vector2 BridgePoint(Vector3 worldPosition)
        {
            Vector3 local = bridgeInterior.InverseTransformPoint(worldPosition);
            return new Vector2(local.x, local.z);
        }

        private void SetPiloting(bool active)
        {
            piloting = active;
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
            int state = piloting ? (shipState.RouteActive ? 3 : shipState.HasDestination ? 4 : 2)
                : (NearConsole() ? (network.SeatOccupied ? 7 : shipState.RouteActive ? 5 : 1)
                    : shipState.RouteActive ? 6 : 0);
            if (state == hudState && networkStatus == network.Status)
                return;

            hudState = state;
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
                _ => "WASD  Walk    |    Mouse  Look    |    Esc  Release cursor"
            };
            minimap.SetControls(controls + "\n" + networkStatus + "    |    F5 Host    F6 Join    F7 Leave");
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
