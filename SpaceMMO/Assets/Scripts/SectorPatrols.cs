using System;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed class SectorPatrols
    {
        private const int MobsPerPatrol = 2;
        private readonly Vector2[] centers;
        private readonly Mob[] mobs;
        private readonly float respawnDelay;

        public float Time { get; private set; }
        public uint AliveMask { get; private set; }

        public SectorPatrols(Vector2[] centers, DefenseConfig[] types, DroneOrbit first, DroneOrbit second,
            float respawnDelay, DroneOrbit startOrbit = null, DefenseConfig startDefense = null)
        {
            if (centers.Length == 0 || centers.Length != types.Length ||
                centers.Length > sizeof(uint) * 8 / MobsPerPatrol)
                throw new ArgumentException("The sector must define between 1 and 16 patrols with defense configs.");

            this.centers = centers;
            this.respawnDelay = Mathf.Max(.1f, respawnDelay);
            mobs = new Mob[centers.Length * MobsPerPatrol];
            for (int i = 0; i < centers.Length; i++)
            {
                Vector2 offset = centers[i] - centers[0];
                mobs[i * MobsPerPatrol] = i == 0 && startOrbit != null
                    ? new Mob(startOrbit, startDefense)
                    : new Mob(first.At(first.Center + offset), types[i]);
                mobs[i * MobsPerPatrol + 1] = new Mob(second.At(second.Center + offset), types[i]);
            }
            RefreshAliveMask();
        }

        public Mob GetMob(byte patrol, byte contact) => mobs[patrol * MobsPerPatrol + contact - 1];

        public byte FindNearbyPatrol(Vector2 point, byte current)
        {
            float best = Vector2.Distance(point, centers[current]);
            if (best <= 36f) return current;

            byte nearest = current;
            for (byte i = 0; i < centers.Length; i++)
            {
                float distance = Vector2.Distance(point, centers[i]);
                if (distance + 5f >= best) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        public void Step(float dt, MobDefinition firstMob, Vector2 ship, bool engaged)
        {
            Time += dt;
            foreach (var mob in mobs)
            {
                if (mob.Defense.Armor > 0)
                    mob.Defense.Step(dt);
                else if (Time >= mob.RespawnAt)
                {
                    mob.Defense.Restore();
                    mob.RespawnAt = float.PositiveInfinity;
                }
                else if (float.IsPositiveInfinity(mob.RespawnAt))
                    mob.RespawnAt = Time + respawnDelay;

                if (mob == mobs[0] && firstMob != null)
                    mob.Orbit.StepMob(Time, dt, firstMob, ship, engaged, mob.Defense.Armor > 0);
                else mob.Orbit.SetTime(Time);
            }
            RefreshAliveMask();
        }

        public bool ScheduleRespawn(byte patrol, byte contact)
        {
            int index = patrol * MobsPerPatrol + contact - 1;
            var mob = mobs[index];
            if (mob.Defense.Armor > 0 || !float.IsPositiveInfinity(mob.RespawnAt))
                return false;

            mob.RespawnAt = Time + respawnDelay;
            AliveMask &= ~(1u << index);
            return true;
        }

        private void RefreshAliveMask()
        {
            uint mask = 0;
            for (int index = 0; index < mobs.Length; index++)
                if (mobs[index].Defense.Armor > 0)
                    mask |= 1u << index;
            AliveMask = mask;
        }

        internal sealed class Mob
        {
            public readonly DroneOrbit Orbit;
            public readonly Defense Defense;
            public float RespawnAt = float.PositiveInfinity;

            public Mob(DroneOrbit orbit, DefenseConfig config)
            {
                Orbit = orbit;
                Defense = new Defense(config);
            }
        }
    }
}
