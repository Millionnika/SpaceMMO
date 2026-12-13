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
        private const int CrewPayloadSize = PointSize + 3 * sizeof(float);
        private const int ActionPayloadSize = sizeof(byte) + PointSize;
        private const int SnapshotPayloadSize = 3 * PointSize + 2 * sizeof(float) + 2 * sizeof(bool) + sizeof(ulong);

        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private Vector2 bridgeHalfSize = new Vector2(4.4f, 4.9f);

        private NetworkManager manager;
        private FlightAuthority authority;
        private FlightSnapshot received;
        private ulong? guest;
        private float nextSend;
        private bool hasSnapshot;

        internal Vector2 LocalPosition { private get; set; }
        internal float LocalHeading { private get; set; }
        internal PilotCommand LocalCommand { private get; set; }
        internal Vector2 OtherPosition { get; private set; } = new Vector2(1.5f, -2f);
        internal float OtherHeading { get; private set; }
        internal bool HasOther => manager.IsHost ? guest.HasValue : manager.IsConnectedClient && hasSnapshot;
        internal bool IsRemoteClient => manager.IsClient && !manager.IsHost;
        internal ulong LocalId => IsRemoteClient ? manager.LocalClientId : NetworkManager.ServerClientId;
        internal bool HasLocalSeat => (!IsRemoteClient || hasSnapshot) && Snapshot.Pilot == LocalId;
        internal bool SeatOccupied => Snapshot.Pilot != FlightAuthority.NoPilot;
        internal string Status { get; private set; } = "Solo";

        internal FlightSnapshot Snapshot
        {
            get
            {
                if (IsRemoteClient)
                    return received;

                var ship = authority.Ship;
                return new FlightSnapshot
                {
                    Position = ship.Position,
                    Heading = ship.Heading,
                    HasDestination = ship.Destination.HasValue,
                    Destination = ship.Destination.GetValueOrDefault(),
                    RouteActive = ship.RouteActive,
                    Pilot = authority.Pilot
                };
            }
        }

        private enum ActionKind : byte { ClaimSeat, ReleaseSeat, Route, Resume }

        internal void Initialize(FlightAuthority flightAuthority)
        {
            authority = flightAuthority;
            manager = GetComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = GetComponent<UnityTransport>();
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.ProtocolVersion = 1;
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            received.Pilot = FlightAuthority.NoPilot;
        }

        internal bool StartSession(bool host)
        {
            if (manager.IsListening || manager.ShutdownInProgress)
                return false;

            authority.Release(NetworkManager.ServerClientId);
            hasSnapshot = false;
            received = new FlightSnapshot { Pilot = FlightAuthority.NoPilot };
            GetComponent<UnityTransport>().SetConnectionData(address, port, address);
            if (!(host ? manager.StartHost() : manager.StartClient()))
            {
                Status = "Connection failed";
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
            return true;
        }

        internal void StopSession()
        {
            if (!manager.IsListening)
                return;
            if (guest.HasValue)
                authority.Release(guest.Value);
            guest = null;
            hasSnapshot = false;
            manager.Shutdown();
            Status = "Solo";
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId || !guest.HasValue;
            response.CreatePlayerObject = false;
            response.Reason = response.Approved ? string.Empty : "Bridge already has two crew members.";
            if (response.Approved && request.ClientNetworkId != NetworkManager.ServerClientId)
                guest = request.ClientNetworkId;
        }

        private void Connected(ulong id)
        {
            if (manager.IsHost && id == NetworkManager.ServerClientId)
                return;

            Status = manager.IsHost ? "Host - crew aboard" : "Connected - syncing";
            Debug.Log($"SpaceMMO: {Status}");
        }

        private void Disconnected(ulong id)
        {
            if (guest == id)
            {
                authority.Release(id);
                guest = null;
                OtherPosition = new Vector2(1.5f, -2f);
                OtherHeading = 0f;
                Status = "Host - waiting for crew";
            }
            else if (!manager.IsHost)
            {
                hasSnapshot = false;
                received.Pilot = FlightAuthority.NoPilot;
                Status = "Disconnected";
            }
        }

        internal void Tick(float deltaTime)
        {
            if (!IsRemoteClient)
            {
                authority.SetManual(LocalId, LocalCommand);
                authority.Step(deltaTime);
            }

            if (Time.unscaledTime < nextSend)
                return;
            nextSend = Time.unscaledTime + SendInterval;

            if (manager.IsConnectedClient && IsRemoteClient)
                SendCrew();
            else if (manager.IsHost && guest.HasValue && manager.ConnectedClients.ContainsKey(guest.Value))
                SendSnapshot(guest.Value);
        }

        internal void RequestSeat(bool release) =>
            SendAction(release ? ActionKind.ReleaseSeat : ActionKind.ClaimSeat, LocalPosition);
        internal void SetDestination(Vector2 point) => SendAction(ActionKind.Route, point);
        internal void ResumeRoute() => SendAction(ActionKind.Resume, default);

        private void SendAction(ActionKind kind, Vector2 point)
        {
            if (!IsRemoteClient)
            {
                ApplyAction(LocalId, kind, point);
                return;
            }

            if (!manager.IsConnectedClient)
                return;
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe((byte)kind);
            writer.WriteValueSafe(point);
            manager.CustomMessagingManager.SendNamedMessage(ActionMessage, NetworkManager.ServerClientId, writer,
                NetworkDelivery.ReliableSequenced);
        }

        private void ApplyAction(ulong sender, ActionKind kind, Vector2 point)
        {
            switch (kind)
            {
                case ActionKind.ClaimSeat when IsInsideBridge(point):
                    authority.ClaimSeat(sender, point);
                    break;
                case ActionKind.ReleaseSeat:
                    authority.Release(sender);
                    break;
                case ActionKind.Route:
                    authority.SetDestination(sender, point);
                    break;
                case ActionKind.Resume:
                    authority.ResumeRoute(sender);
                    break;
            }
        }

        private void SendCrew()
        {
            using var writer = new FastBufferWriter(32, Allocator.Temp);
            writer.WriteValueSafe(LocalPosition);
            writer.WriteValueSafe(LocalHeading);
            writer.WriteValueSafe(LocalCommand.Throttle);
            writer.WriteValueSafe(LocalCommand.Turn);
            manager.CustomMessagingManager.SendNamedMessage(CrewMessage, NetworkManager.ServerClientId, writer,
                NetworkDelivery.UnreliableSequenced);
        }

        private void ReadCrew(ulong sender, FastBufferReader reader)
        {
            if (guest != sender || !HasPayload(reader, CrewPayloadSize))
                return;
            reader.ReadValueSafe(out Vector2 position);
            reader.ReadValueSafe(out float heading);
            reader.ReadValueSafe(out float throttle);
            reader.ReadValueSafe(out float turn);
            if (IsInsideBridge(position) && float.IsFinite(heading))
            {
                OtherPosition = position;
                OtherHeading = heading;
            }
            if (float.IsFinite(throttle) && float.IsFinite(turn))
                authority.SetManual(sender, new PilotCommand(throttle, turn));
        }

        private void ReadAction(ulong sender, FastBufferReader reader)
        {
            if (guest != sender || !HasPayload(reader, ActionPayloadSize))
                return;
            reader.ReadValueSafe(out byte kind);
            reader.ReadValueSafe(out Vector2 point);
            ApplyAction(sender, (ActionKind)kind, point);
        }

        private void SendSnapshot(ulong target)
        {
            var state = Snapshot;
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            writer.WriteValueSafe(state.Position);
            writer.WriteValueSafe(state.Heading);
            writer.WriteValueSafe(state.Destination);
            writer.WriteValueSafe(state.HasDestination);
            writer.WriteValueSafe(state.RouteActive);
            writer.WriteValueSafe(state.Pilot);
            writer.WriteValueSafe(LocalPosition);
            writer.WriteValueSafe(LocalHeading);
            manager.CustomMessagingManager.SendNamedMessage(SnapshotMessage, target, writer,
                NetworkDelivery.UnreliableSequenced);
        }

        private void ReadSnapshot(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId || !HasPayload(reader, SnapshotPayloadSize))
                return;
            reader.ReadValueSafe(out received.Position);
            reader.ReadValueSafe(out received.Heading);
            reader.ReadValueSafe(out received.Destination);
            reader.ReadValueSafe(out received.HasDestination);
            reader.ReadValueSafe(out received.RouteActive);
            reader.ReadValueSafe(out received.Pilot);
            reader.ReadValueSafe(out Vector2 otherPosition);
            reader.ReadValueSafe(out float otherHeading);
            OtherPosition = otherPosition;
            OtherHeading = otherHeading;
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
