using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class SectorPatrols
    {
        private int customStart = int.MaxValue;
        private readonly List<Wave> waves = new();

        private void SetGroups(SpawnLayout layout, RailgunConfig gun, Vector2 extent, DroneOrbit template, DefenseConfig fallback)
        {
            customStart = layout.Legacy;
            for (int i = customStart; i < mobs.Length; i++)
            {
                var group = layout.Groups[i];
                if (group == null)
                {
                    mobs[i] = new Mob(0, template.At(Vector2.zero), fallback);
                    mobs[i].Defense.Hit(int.MaxValue);
                    continue;
                }
                if (i == customStart || layout.Groups[i-1] != group)
                    waves.Add(new Wave(group, i, extent));
                var card = layout.Cards[i];
                var mob = new Mob(0, template.At(group.center), layout.Stats[i])
                {
                    Wave = waves[waves.Count-1], Definition = card, Battery = new MobBattery(card, gun)
                };
                mob.Defense.Hit(int.MaxValue);
                mob.RespawnAt = 0;
                mobs[i] = mob;
            }
            foreach (var wave in waves) wave.Tick(this);
        }

        internal sealed class Wave
        {
            public readonly SpawnGroup Config;
            public int Leader { get; private set; } = -1;
            private readonly int first, end;
            private readonly Vector2 extent;
            private float next, until;
            private int waypoint, direction = 1;
            private Vector2 destination;
            private bool waiting;
            private int live;
            private uint attacker;

            public void Alert(uint shipId) => attacker = shipId;

            public Wave(SpawnGroup config, int start, Vector2 extent)
            {
                Config = config;
                first = start;
                end = start + config.Count;
                this.extent = extent;
                next = config.periodic ? config.intervalMinutes * 60 : 0;
                destination = config.center;
            }

            public void Death(float time)
            {
                if (--live == 0 && !Config.periodic) next = time + Config.delay;
            }

            private Vector2 Clamp(Vector2 p) => Vector2.Min(extent, Vector2.Max(-extent, p));

            private Vector2 RandomPoint(System.Random random, float radius)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                return Clamp(Config.center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) *
                    (radius * Mathf.Sqrt((float)random.NextDouble())));
            }

            public void Tick(SectorPatrols sector, IReadOnlyList<FlightAuthority> fleet = null, bool timersOnly = false)
            {
                var mobs = sector.mobs;
                float time = sector.Time;
                bool wave = Config.periodic || Config.together;
                bool start = live == 0 && time >= next;
                if (Config.periodic && time >= next)
                {
                    next += Config.intervalMinutes * 60;
                    start = live == 0 && sector.random.NextDouble() * 100 < Config.chance;
                }
                if (start)
                {
                    attacker = 0;
                    destination = Config.center;
                    waiting = false;
                    waypoint = -1;
                    direction = 1;
                }
                Leader = -1;
                for (int i = first; i < end; i++)
                {
                    var m = mobs[i];
                    if (m.Defense.Armor == 0)
                    {
                        if (m.ArrivalAt == 0)
                        {
                            if (wave ? !start : time < m.RespawnAt) continue;
                            live++;
                            m.Orbit.Deploy(RandomPoint(sector.random, Config.radius));
                            m.ArrivalAt = time + Config.LeadTime;
                        }
                        if (time < m.ArrivalAt) continue;
                        m.ArrivalAt = 0;
                        m.Respawn(sector.ids.Allocate());
                        sector.living.Add(m.Id, m);
                    }
                    if (Leader < 0 || i == first + Config.leader) Leader = i;
                }
                if (timersOnly || Leader < 0) return;
                var pilot = mobs[Leader].Orbit;
                if (fleet != null && AcquireTargets(sector, fleet))
                {
                    waiting = false;
                    return;
                }
                Advance(pilot.Position, time, sector.random);
                int rank = 0;
                for (int i = first; i < end; i++)
                {
                    var m = mobs[i];
                    if (m.Defense.Armor <= 0) continue;
                    if (i == Leader) m.Orbit.PatrolGoal = destination;
                    else
                    {
                        var offset = Offset(++rank);
                        var anchor = Config.formation == Formation.Loose && Config.leader < 0 ? destination : pilot.Position;
                        if (Config.formation == Formation.Wedge || Config.formation == Formation.Line)
                        {
                            float yaw = pilot.Heading * Mathf.Deg2Rad;
                            float sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
                            offset = new Vector2(offset.x * cos + offset.y * sin, offset.y * cos - offset.x * sin);
                        }
                        m.Orbit.PatrolGoal = Clamp(anchor + offset);
                    }
                }
            }

            private bool AcquireTargets(SectorPatrols sector, IReadOnlyList<FlightAuthority> fleet)
            {
                FlightAuthority retaliation = null;
                if (attacker != 0)
                    for (int i = 0; i < fleet.Count; i++)
                    {
                        var ship = fleet[i];
                        if (ship.ShipId != attacker || ship.Protected || ship.Combat.ShipDefense.Armor <= 0) continue;
                        retaliation = ship;
                        break;
                    }

                float limit = Config.leash * Config.leash;
                bool pursuingAttacker = false;
                FlightAuthority contact = null;
                // Resolve detection before movement so the leader can react to a wingman's sighting.
                for (int i = first; i < end; i++)
                {
                    var mob = sector[i];
                    if (mob.Defense.Armor <= 0) continue;
                    if (retaliation != null && mob.Definition.disposition != MobDisposition.Peaceful &&
                        (retaliation.Ship.Position - mob.Orbit.Position).sqrMagnitude <= limit)
                    {
                        mob.PatrolTarget = retaliation;
                        pursuingAttacker = true;
                        continue;
                    }
                    mob.PatrolTarget = sector.ChooseTarget(mob, mob.Definition, fleet);
                    if (mob.PatrolTarget != null && (contact == null || i == Leader))
                        contact = mob.PatrolTarget;
                }
                if (!pursuingAttacker) attacker = 0;
                if (contact == null) return pursuingAttacker;
                for (int i = first; i < end; i++)
                {
                    var mob = sector[i];
                    if (mob.Defense.Armor <= 0 || mob.PatrolTarget != null ||
                        mob.Definition.disposition != MobDisposition.Aggressive) continue;
                    if ((contact.Ship.Position - mob.Orbit.Position).sqrMagnitude <= limit)
                        mob.PatrolTarget = contact;
                }
                return true;
            }

            private Vector2 Offset(int rank)
            {
                int row = (rank + 1) / 2;
                int side = rank % 2 == 0 ? 1 : -1;
                if (Config.formation == Formation.Wedge) return new Vector2(row * side, -row) * Config.spacing;
                if (Config.formation == Formation.Line) return Vector2.right * (row * side * Config.spacing);
                if (Config.formation == Formation.Loose)
                    return new Vector2(Mathf.Sin(rank * 2.4f), Mathf.Cos(rank * 2.4f)) * (Config.spacing * Mathf.Sqrt(rank));
                float angle = rank * Mathf.PI * 2 / Mathf.Max(1, live - 1);
                return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Config.spacing;
            }

            private void Advance(Vector2 position, float time, System.Random random)
            {
                if (Config.motion == SpawnMotion.Hold || (position - destination).sqrMagnitude > 1f) return;
                if (Config.motion == SpawnMotion.Wander)
                {
                    destination = RandomPoint(random, Config.wander);
                    return;
                }
                var route = Config.route;
                if (!waiting)
                {
                    until = time + (waypoint < 0 ? 0 : route[waypoint].wait);
                    waiting = true;
                }
                if (time < until) return;
                waiting = false;
                if (Config.mode == RouteMode.Random)
                {
                    if (route.Count == 1) waypoint = waypoint == 0 ? -1 : 0;
                    else waypoint = waypoint < 0 ? random.Next(route.Count) :
                        (waypoint + 1 + random.Next(route.Count - 1)) % route.Count;
                }
                else
                {
                    if (Config.mode == RouteMode.PingPong && (waypoint == route.Count - 1 || waypoint == -1))
                        direction = waypoint == -1 ? 1 : -1;
                    waypoint += direction;
                    if (waypoint >= route.Count) waypoint = -1;
                }
                destination = waypoint < 0 ? Config.center : route[waypoint].point;
            }
        }
    }
}
