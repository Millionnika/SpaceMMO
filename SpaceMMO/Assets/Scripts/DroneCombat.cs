using UnityEngine;

namespace SpaceMMO
{
    internal sealed class DroneCombat
    {
        private readonly int maxHealth;
        private readonly int damage;
        private readonly float range;
        private readonly float interval;
        private readonly float hitChance;
        private readonly float flightTime;
        private readonly System.Random random = new System.Random();
        private bool willHit;
        private byte shotTarget;
        private readonly int[] healthByTarget = new int[3];

        public byte Target { get; set; }
        public bool AutoFire { get; set; }
        public int ShotId { get; private set; }
        public float ShotAge { get; private set; }
        public float FlightTime => flightTime;
        public bool InRange(Vector2 ship, Vector2 target) => (target - ship).sqrMagnitude <= range * range;
        public float Range => range;
        public Vector2 ShotOrigin { get; private set; }
        public Vector2 ShotEnd { get; private set; }

        public DroneCombat(int health, int damage, float range, float interval, float hitChance,
            float flightTime)
        {
            maxHealth = health;
            RestoreTarget(1);
            RestoreTarget(2);
            this.damage = damage;
            this.range = range;
            this.interval = Mathf.Max(interval, flightTime);
            this.hitChance = hitChance;
            this.flightTime = flightTime;
        }

        public int Health(byte target) => healthByTarget[target];

        public void RestoreTarget(byte target) => healthByTarget[target] = maxHealth;

        public byte Step(float dt, Vector2 ship, Vector2 target, Vector2 targetAtImpact)
        {
            float previousAge = ShotAge;
            ShotAge += dt;
            if (ShotId != 0 && previousAge < flightTime && ShotAge >= flightTime && willHit)
            {
                healthByTarget[shotTarget] = Mathf.Max(0, healthByTarget[shotTarget] - damage);
                if (healthByTarget[shotTarget] == 0)
                    return shotTarget;
            }

            Vector2 offset = target - ship;
            if (Target == 0 || !AutoFire || offset.sqrMagnitude > range * range ||
                (ShotId != 0 && ShotAge < interval))
                return 0;

            Vector2 side = new Vector2(-offset.y, offset.x).normalized;
            bool hit = random.NextDouble() < hitChance;
            Fire(ship, hit ? targetAtImpact : targetAtImpact + side * 2f, hit ? Target : (byte)0);
            return 0;
        }

        public void Fire(Vector2 ship, Vector2 impact, byte target)
        {
            if (ShotId != 0 && ShotAge < interval)
                return;
            ShotId++;
            ShotAge = 0f;
            ShotOrigin = ship;
            shotTarget = target;
            willHit = target != 0;
            ShotEnd = impact;
        }
    }
}
