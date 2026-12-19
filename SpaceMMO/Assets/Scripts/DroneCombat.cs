using UnityEngine;

namespace SpaceMMO
{
    internal sealed class DroneCombat
    {
        private readonly int damage;
        private readonly float range;
        private readonly float interval;
        private readonly float flightTime;
        private readonly System.Random random = new System.Random();
        private bool willHit;
        private byte shotTarget;
        private readonly Defense[] defenses;
        public Defense ShipDefense => defenses[0];

        public byte Target { get; set; }
        public const int SlotCount = 4;
        public const int ProjectileCount = SlotCount + 2;
        public readonly RailState[] Rails = new RailState[ProjectileCount];
        private readonly RailgunConfig enemyGun;
        private readonly float alertRange;
        private readonly bool[] alerted = new bool[2];
        private readonly byte[] impacts = new byte[SlotCount];
        private readonly RailgunConfig[] weapons;
        public bool AutoFire
        {
            get
            {
                foreach (var rail in Rails)
                    if (rail.Armed)
                        return true;
                return false;
            }
        }
        public int ShotId { get; private set; }
        public float ShotAge { get; private set; }
        public float FlightTime => flightTime;
        public bool InRange(Vector2 ship, Vector2 target) => (target - ship).sqrMagnitude <= range * range;
        public float Range => range;
        public Vector2 ShotOrigin { get; private set; }
        public Vector2 ShotEnd { get; private set; }

        public DroneCombat(DefenseConfig shipConfig, int damage, float range, float interval,
            float flightTime, RailgunConfig[] weapons, RailgunConfig enemyGun, float alertRange)
        {
            this.enemyGun = enemyGun;
            this.alertRange = alertRange;
            this.weapons = weapons;
            defenses = new Defense[3];
            defenses[0] = new Defense(shipConfig);
            this.damage = damage;
            this.range = range;
            this.interval = Mathf.Max(interval, flightTime);
            this.flightTime = flightTime;
        }

        public int Health(byte target) => defenses[target].Armor;
        public int Shield(byte target) => defenses[target].Shield;

        public void Assign(int index, byte target, bool armed)
        {
            if (weapons[index] == null) return;
            Rails[index].Armed = armed;
            Rails[index].Target = armed ? target : (byte)0;
        }

        public void AssignWaiting(byte target)
        {
            for (int i = 0; i < SlotCount; i++)
                if (Rails[i].Armed && Rails[i].Target == 0)
                    Assign(i, target, true);
        }

        public void ReplaceTarget(byte destroyed)
        {
            alerted[destroyed - 1] = false;
            for (int i = 0; i < SlotCount; i++)
            {
                if (impacts[i] == destroyed)
                    impacts[i] = 0;
                if (Rails[i].Target == destroyed)
                {
                    byte other = (byte)(3 - destroyed);
                    Assign(i, Rails[i].Retarget && Health(other) > 0 ? other : (byte)0, true);
                }
            }
            if (shotTarget == destroyed)
                willHit = false;
        }

        public void Step(float dt, Vector2 ship, float heading, DroneOrbit first, DroneOrbit second)
        {
            ShipDefense.Step(dt);
            if (protectedArea) return;
            float previousAge = ShotAge;
            ShotAge += dt;
            if (ShotId != 0 && previousAge < flightTime && ShotAge >= flightTime && willHit)
            {
                defenses[shotTarget].Hit(damage);
                alerted[shotTarget - 1] = true;
            }

            float yaw = heading * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            for (int i = 0; i < SlotCount; i++)
            {
                ref RailState rail = ref Rails[i];
                var config = weapons[i];
                if (config == null) continue;
                rail.Age += dt;
                if (impacts[i] != 0 && rail.Age >= config.travel)
                {
                    byte id = impacts[i];
                    impacts[i] = 0;
                    defenses[id].Hit(config.damage);
                    alerted[id - 1] = true;
                }
                if (!rail.Armed || rail.Target == 0 || Health(rail.Target) == 0 ||
                    (rail.Sequence > 0 && rail.Age < Mathf.Max(config.reload, config.travel)))
                    continue;
                var drone = rail.Target == 1 ? first : second;
                Vector2 offset = drone.Position - ship;
                if (offset.sqrMagnitude > config.range * config.range)
                    continue;
                rail.Sequence++;
                rail.Age = 0;
                rail.Origin = ship + right * ((i - 1.5f) * .48f);
                rail.End = drone.PredictPosition(config.travel);
                if (random.NextDouble() < config.accuracy)
                    impacts[i] = rail.Target;
                else
                    rail.End += new Vector2(-offset.y, offset.x).normalized * 2f;
            }
            StepEnemy(0, first.Position, ship, dt);
            StepEnemy(1, second.Position, ship, dt);
        }

        private MobDefinition firstMob;
        public bool Pursuing => firstMob != null && alerted[0] && Health(1) > 0;
        public void EndPursuit() => alerted[0] = false;

        private void StepEnemy(int index, Vector2 position, Vector2 ship, float dt)
        {
            var mob = index == 0 ? firstMob : null;
            var gun = mob != null ? mob.PrimaryGun : enemyGun;
            if (gun == null || (mob != null && mob.disposition == MobDisposition.Peaceful)) return;
            ref var shot = ref Rails[SlotCount + index];
            float previous = shot.Age;
            shot.Age += dt;
            if (shot.Sequence > 0 && previous < gun.travel && shot.Age >= gun.travel && shot.Target != 0)
                ShipDefense.Hit(mob != null ? Mathf.RoundToInt(gun.damage * mob.damageMultiplier) : gun.damage);

            Vector2 offset = ship - position;
            float detection = mob != null ? mob.detectionRange : alertRange;
            if (offset.sqrMagnitude > gun.range * gun.range)
            {
                if (mob == null) alerted[index] = false;
                return;
            }
            else if ((mob == null || mob.disposition == MobDisposition.Aggressive) && offset.sqrMagnitude <= detection * detection)
                alerted[index] = true;

            if (!alerted[index] || Health((byte)(index + 1)) == 0 || ShipDefense.Armor == 0 ||
                (shot.Sequence > 0 && shot.Age < Mathf.Max(gun.travel, gun.reload)))
                return;

            shot.Sequence++;
            shot.Age = 0;
            shot.Origin = position;
            shot.Target = random.NextDouble() < gun.accuracy ? (byte)1 : (byte)0;
            shot.End = ship + new Vector2(-offset.y, offset.x).normalized * 2f;
        }

        private bool protectedArea;

        public void SetContacts(Defense first, Defense second, MobDefinition mob = null)
        {
            firstMob = mob;
            defenses[1] = first;
            defenses[2] = second;
            Disengage();
        }

        public void SetProtected(bool active)
        {
            if (active && !protectedArea) Disengage();
            protectedArea = active;
        }

        public void ResetShip()
        {
            ShipDefense.Restore();
            Disengage();
        }

        private void Disengage()
        {
            Target = 0;
            ShotId = 0;
            ShotAge = 0;
            willHit = false;
            System.Array.Clear(alerted, 0, alerted.Length);
            System.Array.Clear(impacts, 0, impacts.Length);
            for (int i = 0; i < Rails.Length; i++)
                Rails[i] = new RailState { Retarget = Rails[i].Retarget };
        }

        public void Fire(Vector2 ship, Vector2 impact, byte target)
        {
            if (protectedArea || (ShotId != 0 && ShotAge < interval))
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
