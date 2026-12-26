using UnityEngine;
using Unity.Netcode;

namespace SpaceMMO
{
    internal static class SnapshotCodec
    {
        internal static FlightSnapshot Capture(FlightAuthority authority, uint guestPlayerId)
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

        // Cosmetic projectile coordinates only. Gameplay positions retain full precision.
        internal static void WritePoint(FastBufferWriter writer, Vector2 point)
        {
            writer.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(point.x * 64), short.MinValue, short.MaxValue));
            writer.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(point.y * 64), short.MinValue, short.MaxValue));
        }

        internal static Vector2 ReadPoint(FastBufferReader reader)
        {
            reader.ReadValueSafe(out short x);
            reader.ReadValueSafe(out short y);
            return new Vector2(x, y) / 64;
        }

        internal static int Nearby(FlightAuthority own, System.Collections.Generic.List<FlightAuthority> ships,
            PrototypeNetwork.PeerShip[] output, PrototypeNetwork.PeerShot[] shots, out int shotCount, float visibilityMargin)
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
                output[count++] = new PrototypeNetwork.PeerShip { Id = actor.ShipId, Hull = actor.HullIndex, Position = sim.Position,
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
                    shots[shotCount++] = new PrototypeNetwork.PeerShot {
                        Source = actor.ShipId, Slot = slot, Sequence = sequence, Age = age, Duration = duration,
                        Start = new Vector3(start.x,sim.Altitude,start.y),
                        End = new Vector3(end.x,endHeight,end.y)
                    };
                }
            }
            return count;
        }

        // Most HP values fit in one byte. Keep exact values for bosses.
        internal static void WriteHealth(FastBufferWriter writer, int value)
        {
            if ((uint)value < byte.MaxValue) writer.WriteValueSafe((byte)value);
            else { writer.WriteValueSafe(byte.MaxValue); writer.WriteValueSafe(value); }
        }

        internal static int ReadHealth(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte value);
            if (value != byte.MaxValue) return value;
            reader.ReadValueSafe(out int full);
            return full;
        }
    }
}
