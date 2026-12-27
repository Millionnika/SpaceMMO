using UnityEngine;
using Unity.Collections;
using Unity.Netcode;
using static SpaceMMO.SnapshotCodec;

namespace SpaceMMO
{
    public sealed partial class PrototypeNetwork
    {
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

        private readonly PeerShip[] outgoing = new PeerShip[64];

        internal void WriteSnapshot(FastBufferWriter writer, SectorFleet.Member member,
            System.Collections.Generic.List<FlightAuthority> ships)
        {
            var authority = member.Ship;
            var state = Capture(authority, member.Player);
            int nearby = Nearby(authority, ships, outgoing, outgoingShots, out int shotCount, visibilityMargin);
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

        private void RejectSnapshot(string detail)
        {
            StopSession();
            failure = "Данные игры и сервера различаются. Проверьте сборку сервера и клиента.";
            Status = "Disconnected";
            ShowConnectionError = true;
            Debug.LogWarning($"SpaceMMO: incompatible snapshot: {detail}");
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
                RejectSnapshot($"sector {sectorId}, contacts {contacts}");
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
            if (slots != authority.Combat.SlotCount || points > ShipSimulation.MaxWaypoints)
            {
                RejectSnapshot($"slots {slots}, expected {authority.Combat.SlotCount}, waypoints {points}");
                return;
            }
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
                Debug.Log($"SpaceMMO: First snapshot ship={received.ShipId} armor={received.ShipArmor} shield={received.ShipShield}");
            }
        }
    }
}
