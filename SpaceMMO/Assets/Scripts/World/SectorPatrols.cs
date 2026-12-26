using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class SectorPatrols
    {
        private const int MobsPerPatrol = 2;
        public int Count => mobs.Length;
        public Mob this[int index] => mobs[index];
        private readonly Mob[] mobs;
        private readonly SectorIdentity ids;
        private readonly Dictionary<uint, Mob> living;
        private readonly float respawnDelay;
        private readonly System.Random random = new();
        private readonly MobDefinition firstMob;
        private readonly MobMotion motion;
        private readonly float alertRange;
        private SpaceBody[] bodies = System.Array.Empty<SpaceBody>();

        public void SetBodies(SpaceBody[] spaceBodies) => bodies = spaceBodies ?? System.Array.Empty<SpaceBody>();

        private double elapsed;
        public float Time => (float)elapsed;
        public MobState[] States { get; }

        public SectorPatrols(SectorIdentity ids, Vector2[] centers, DefenseConfig[] types, DroneOrbit first, DroneOrbit second,
            float respawnDelay, DroneOrbit startOrbit, DefenseConfig startDefense, MobDefinition firstMob,
            MobMotion motion, RailgunConfig gun, float alertRange, MobDefinition[] definitions = null, SpawnLayout layout = null, Vector2 extent = default)
        {
            if (centers.Length == 0 || centers.Length != types.Length)
                throw new ArgumentException("Each patrol needs a defense config.");
            this.firstMob = firstMob;
            this.motion = motion;
            this.alertRange = alertRange;
            this.ids = ids;
            this.respawnDelay = Mathf.Max(.1f, respawnDelay);
            mobs = new Mob[centers.Length * MobsPerPatrol];
            int originalGroups = layout?.Legacy / 2 ?? centers.Length;
            for (int i = 0; i < originalGroups; i++)
            {
                Vector2 offset = centers[i] - centers[0];
                int tier = i * 3 / originalGroups;
                var styleA = tier == 0 ? DroneOrbit.BehaviorStyle.Interceptor : tier == 1 ? DroneOrbit.BehaviorStyle.Escort : DroneOrbit.BehaviorStyle.Heavy;
                var styleB = tier == 0 ? DroneOrbit.BehaviorStyle.Scout : tier == 1 ? DroneOrbit.BehaviorStyle.Escort : DroneOrbit.BehaviorStyle.Heavy;
                mobs[i * MobsPerPatrol] = i == 0 && startOrbit != null
                    ? new Mob(ids.Allocate(), startOrbit, startDefense)
                    : new Mob(ids.Allocate(), first.At(first.Center + offset, styleA), types[i]);
                if (i == 0 && startOrbit != null) startOrbit.Style = DroneOrbit.BehaviorStyle.Interceptor;
                mobs[i * MobsPerPatrol + 1] = new Mob(ids.Allocate(), second.At(second.Center + offset, styleB), types[i]);
            }
            living = new Dictionary<uint, Mob>(mobs.Length);
            for (int idx = 0; idx < originalGroups * MobsPerPatrol; idx++)
            {
                var mob = mobs[idx];
                MobDefinition def = idx == 0 ? firstMob : ResolveDefinition(idx, originalGroups, definitions);
                mob.Definition = def;
                mob.Battery = new MobBattery(def, gun);
                living.Add(mob.Id, mob);
            }
            if (layout != null) SetGroups(layout, gun, extent, first, types[0]);
            States = new MobState[mobs.Length];
        }

        private static MobDefinition ResolveDefinition(int mobIndex, int patrolCount, MobDefinition[] definitions)
        {
            if (definitions == null || definitions.Length == 0) return null;
            int patrolIdx = mobIndex / MobsPerPatrol;
            // Группировка по уровням патрулей: лёгкие перехватчики, эскорт, тяжёлые.
            int tier = patrolIdx * 3 / Mathf.Max(1, patrolCount);
            int tierIdx = tier == 0 ? (mobIndex % 2) : tier == 1 ? 2 : 3;
            if (tierIdx < definitions.Length && definitions[tierIdx] != null)
                return definitions[tierIdx];
            return definitions[mobIndex % definitions.Length];
        }

        public bool TryGetLiving(uint id, out Mob mob)
        {
            if (living.TryGetValue(id, out mob) && mob.Defense.Armor > 0) return true;
            mob = null;
            return false;
        }

        public void Capture(float travel)
        {
            for (int i = 0; i < mobs.Length; i++)
            {
                var mob = mobs[i];
                States[i] = new MobState
                {
                    Id = mob.Defense.Armor > 0 ? mob.Id : 0,
                    ArrivalLeft = Mathf.Max(0, mob.ArrivalAt - Time),
                    Position = mob.Orbit.Position,
                    Heading = mob.Orbit.Heading,
                    Altitude = mob.Orbit.Altitude,
                    Lead = mob.Orbit.PredictPosition(travel),
                    Armor = mob.Defense.Armor,
                    Shield = mob.Defense.Shield
                };
            }
        }

        private const float IdleInterval = .2f;
        private bool stepped;
        private float idle;

        // Called once after all occupied fleets. A sector must never advance twice.
        internal void TickIdle(float dt)
        {
            if (stepped) { stepped = false; return; }
            idle += dt;
            while (idle >= IdleInterval)
            {
                Simulate(IdleInterval, Array.Empty<FlightAuthority>());
                idle -= IdleInterval;
            }
        }

        internal void FlushIdle()
        {
            if (idle <= 0f) return;
            Simulate(idle, Array.Empty<FlightAuthority>());
            idle = 0f;
        }

        public void Step(float dt, IReadOnlyList<FlightAuthority> fleet)
        {
            stepped = true;
            FlushIdle();
            Simulate(dt, fleet);
        }

        private void Simulate(float dt, IReadOnlyList<FlightAuthority> fleet)
        {
            elapsed += dt;
            foreach (var group in waves) group.Tick(this, fleet);
            for (int index = 0; index < mobs.Length; index++)
            {
                var mob = mobs[index];
                if (mob.Defense.Armor > 0)
                    mob.Defense.Step(dt);
                else if (index >= customStart)
                    continue;
                else if (Time >= mob.RespawnAt)
                {
                    mob.Respawn(ids.Allocate());
                    living.Add(mob.Id, mob);
                }
                else Schedule(mob);

                var settings = mob.Definition;
                int wingIdx = (index & 1) == 0 ? index + 1 : index - 1;
                if (mob.Wave != null) wingIdx = mob.Wave.Leader == index ? -1 : mob.Wave.Leader;
                uint wingAggro = wingIdx >= 0 && wingIdx < mobs.Length && mobs[wingIdx].Defense.Armor > 0
                    ? mobs[wingIdx].Aggro : 0;
                var target = mob.Wave != null ? mob.PatrolTarget :
                    mob.Defense.Armor > 0 ? ChooseTarget(mob, settings, fleet, wingAggro) : null;
                mob.Aggro = target?.ShipId ?? 0;
                bool fleeing = settings != null && settings.fleeBelow > 0 && mob.Defense.Armor <= settings.armor * settings.fleeBelow * .01f;
                Vector2? wingPos = wingIdx >= 0 && wingIdx < mobs.Length && mobs[wingIdx].Defense.Armor > 0
                    ? mobs[wingIdx].Orbit.Position
                    : null;
                float shieldPct = mob.Defense.MaxShield > 0 ? (float)mob.Defense.Shield / mob.Defense.MaxShield : 1f;
                if (mob.Wave != null && target == null) wingPos = null;
                mob.Orbit.StepMob(Time, dt, settings, motion, target?.Ship.Position ?? default,
                    target != null, mob.Defense.Armor > 0, fleeing, mob.Battery.MaxRange, bodies, wingPos, shieldPct);
                mob.Battery.Step(Time, index, mob.Orbit.Position, fleeing ? null : target, fleet, random);
            }
        }

        private FlightAuthority ChooseTarget(Mob mob, MobDefinition settings, IReadOnlyList<FlightAuthority> fleet, uint wingAggro = 0)
        {
            float leash = settings != null ? settings.pursuitRange : Mathf.Max(motion.pursuitRange, 75f);
            if (mob.Wave != null) leash = mob.Wave.Config.leash;
            var disposition = settings != null ? settings.disposition : MobDisposition.Aggressive;
            float radius = settings != null ? settings.detectionRange : Mathf.Max(alertRange, 28f);
            float best = radius * radius;
            FlightAuthority nearest = null;
            for (int i = 0; i < fleet.Count; i++)
            {
                var candidate = fleet[i];
                if (candidate.Protected || candidate.Combat.ShipDefense.Armor <= 0 ||
                    (candidate.Ship.Position - mob.Orbit.Position).sqrMagnitude > leash * leash) continue;
                if (disposition == MobDisposition.Peaceful) continue;
                if (candidate.ShipId == mob.Aggro) return candidate;
                if (disposition == MobDisposition.Aggressive && wingAggro != 0 && candidate.ShipId == wingAggro) return candidate;
                if (disposition != MobDisposition.Aggressive) continue;
                float distance = (candidate.Ship.Position - mob.Orbit.Position).sqrMagnitude;
                if (distance > best) continue;
                nearest = candidate;
                best = distance;
            }
            return nearest;
        }

        public bool ScheduleRespawn(Mob victim) => Schedule(victim);

        private bool Schedule(Mob mob)
        {
            if (mob.Defense.Armor > 0 || !living.Remove(mob.Id)) return false;
            mob.Aggro = 0;
            mob.PatrolTarget = null;
            mob.RespawnAt = Time + (mob.Wave?.Config.delay ?? respawnDelay);
            mob.Wave?.Death(Time);
            return true;
        }

        internal sealed class Mob
        {
            public Wave Wave;
            public FlightAuthority PatrolTarget;
            public float ArrivalAt;
            public uint Aggro;
            public MobDefinition Definition;
            public MobBattery Battery;
            public readonly DroneOrbit Orbit;
            public readonly Defense Defense;
            public float RespawnAt = float.PositiveInfinity;

            public uint Id { get; private set; }

            public void Respawn(uint id)
            {
                Id = id;
                Defense.Restore();
                Battery.Reset();
                RespawnAt = float.PositiveInfinity;
            }

            public Mob(uint id, DroneOrbit orbit, DefenseConfig config)
            {
                Id = id;
                Orbit = orbit;
                Defense = new Defense(config);
            }
        }
    }
}
