using UnityEngine;
using Unity.Collections;
using Unity.Netcode;

namespace SpaceMMO
{
    public sealed partial class PrototypeNetwork
    {
        private enum ActionKind : byte
        {
            ClaimSeat, ReleaseSeat, Route, Resume, SelectTarget, Orbit, OrbitPreset, ClaimGunner,
            WeaponLock, AutoFire, AutoRetarget, FireManual, ToggleRail, RailRetarget, MoveCargo, Dock, Trade, ClaimCaptain, AppendRoute, Jump, Navigate, FirePlayer
        }

        internal void RequestJump() => SendAction(ActionKind.Jump, default);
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
                case ActionKind.Trade when point.x >= 0 && point.x <= (int)Deal.RemoveModuleAt && point.x == (int)point.x &&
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
            member.ReceivedCrew = true;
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

        private static bool HasPayload(FastBufferReader reader, int size) =>
            reader.Length - reader.Position == size;

        private bool IsInsideBridge(Vector2 point) =>
            Mathf.Abs(point.x) <= bridgeHalfSize.x && Mathf.Abs(point.y) <= bridgeHalfSize.y;
    }
}
