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
        private uint shotTarget;
        private SectorPatrols sector;
        public uint ShipId { get; set; }
        public Defense ShipDefense { get; }
        public DefenseConfig Definition { get; }

        public uint Target { get; set; }
        public int SlotCount => weapons.Length;
        public RailState[] Rails { get; private set; }
        public readonly RailgunConfig EnemyGun;
        public readonly float AlertRange;
        private readonly uint[,] impacts;
        private readonly uint[] multiTargetScratch = new uint[RailState.MaxMultiTargets];
        private readonly float[] multiDistScratch = new float[RailState.MaxMultiTargets];
        private readonly RailgunConfig[] weapons;
        internal System.Collections.Generic.IReadOnlyList<FlightAuthority> Players;
        internal FlightAuthority FindPlayer(uint id)
        {
            if (Players == null || id == 0 || id == ShipId) return null;
            for (int i = 0; i < Players.Count; i++)
            {
                var player = Players[i];
                if (player.ShipId == id && player.Combat.sector == sector && player.Combat.ShipDefense.Armor > 0)
                    return player;
            }
            return null;
        }

        public bool AutoFire
        {
            get
            {
                for (int i = 0; i < SlotCount; i++)
                    if (Rails[i].Armed)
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
        public float ShotEndY { get; private set; }

        public DroneCombat(DefenseConfig shipConfig, int damage, float range, float interval,
            float flightTime, RailgunConfig[] weapons, RailgunConfig enemyGun, float alertRange)
        {
            EnemyGun = enemyGun;
            AlertRange = alertRange;
            this.weapons = weapons;
            impacts = new uint[weapons.Length, RailState.MaxMultiTargets];
            Definition = shipConfig;
            ShipDefense = new Defense(shipConfig);
            this.damage = damage;
            this.range = range;
            this.interval = Mathf.Max(interval, flightTime);
            this.flightTime = flightTime;
        }

        public void Equip(int index, RailgunConfig gun)
        {
            weapons[index] = gun;
            for (int k = 0; k < RailState.MaxMultiTargets; k++) impacts[index, k] = 0;
            Rails[index] = default;
        }

        public void Assign(int index, uint target, bool armed)
        {
            if (weapons[index] == null) return;
            Rails[index].Armed = armed;
            Rails[index].Target = armed ? target : 0;
            if (!armed || target == 0) Rails[index].ClearExtraTargets();
        }

        public void AssignWaiting(uint target)
        {
            for (int i = 0; i < SlotCount; i++)
                if (Rails[i].Armed && Rails[i].Target == 0)
                    Assign(i, target, true);
        }

        public void ReplaceTarget(uint deadId, uint next)
        {
            for (int i = 0; i < SlotCount; i++)
                if (Rails[i].Target == deadId)
                    Assign(i, Rails[i].Retarget ? next : 0, true);
        }

        public void Step(float dt, Vector2 ship, float heading)
        {
            ShipDefense.Step(dt);
            if (protectedArea) return;
            float previousAge = ShotAge;
            ShotAge += dt;
            if (ShotId != 0 && previousAge < flightTime && ShotAge >= flightTime && willHit)
            {
                bool manualMissile = weapons != null && weapons.Length > 0 && weapons[0] != null && weapons[0].kind == WeaponKind.Missile;
                if (manualMissile)
                {
                    Hit(shotTarget, damage);
                }
                else if (FindPlayer(shotTarget) is { } pilot)
                {
                    if ((pilot.Ship.Position - ShotEnd).sqrMagnitude + Mathf.Pow(pilot.Ship.Altitude - ShotEndY, 2) <= 2.15f * 2.15f)
                        Hit(shotTarget, damage);
                }
                else if (sector.TryGetLiving(shotTarget, out var manualVictim))
                {
                    Vector3 shotPoint = new(ShotEnd.x, ShotEndY, ShotEnd.y);
                    Vector3 livePoint = new(manualVictim.Orbit.Position.x, manualVictim.Orbit.Altitude, manualVictim.Orbit.Position.y);
                    if ((shotPoint - livePoint).sqrMagnitude <= 2.15f * 2.15f)
                        Hit(shotTarget, damage);
                }
            }

            float yaw = heading * Mathf.Deg2Rad;
            Vector2 right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            for (int i = 0; i < SlotCount; i++)
            {
                ref RailState rail = ref Rails[i];
                var config = weapons[i];
                if (config == null) continue;
                rail.Age += dt;
                bool anyImpact = false;
                for (int k = 0; k < RailState.MaxMultiTargets; k++)
                    if (impacts[i, k] != 0) { anyImpact = true; break; }
                if (anyImpact && rail.Age >= config.travel)
                {
                    for (int k = 0; k < RailState.MaxMultiTargets; k++)
                    {
                        uint impId = impacts[i, k];
                        if (impId == 0) continue;
                        if (config.kind == WeaponKind.Missile)
                            Hit(impId, config.damage);
                        else if (FindPlayer(impId) is { } player && (player.Ship.Position - rail.End).sqrMagnitude <= 2.15f * 2.15f)
                            Hit(impId, config.damage);
                        else if (sector.TryGetLiving(impId, out var impactVictim) &&
                            (impactVictim.Orbit.Position - rail.End).sqrMagnitude <= 2.15f * 2.15f)
                            Hit(impId, config.damage);
                        impacts[i, k] = 0;
                    }
                }
                if (!rail.Armed || (rail.Sequence > 0 && rail.Age < Mathf.Max(config.reload, config.travel)))
                    continue;
                var opponent = FindPlayer(rail.Target);
                if (opponent != null)
                {
                    if (opponent.Protected || (ship - opponent.Ship.Position).sqrMagnitude > config.range * config.range)
                        continue;
                    rail.Sequence++;
                    rail.Travel = config.travel;
                    rail.Age = 0;
                    rail.Origin = ship + right * ((i - (SlotCount - 1) * .5f) * .48f);
                    rail.ClearExtraTargets();
                    rail.End = opponent.Ship.Position + opponent.Ship.Velocity * config.travel;
                    if (random.NextDouble() < config.accuracy) impacts[i, 0] = opponent.ShipId;
                    else rail.End += right * 2.4f;
                    continue;
                }
                int maxTargets = config.EffectiveMaxTargets;
                int targetCount = CollectTargets(rail.Target, ship, config.range, maxTargets);
                if (targetCount == 0)
                    continue;

                rail.Sequence++;
                rail.Travel = config.travel;
                rail.Age = 0;
                rail.Origin = ship + right * ((i - (SlotCount - 1) * .5f) * .48f);
                rail.ClearExtraTargets();
                uint primaryId = multiTargetScratch[0];
                rail.Target = primaryId;
                for (int k = 0; k < targetCount; k++)
                {
                    uint tid = multiTargetScratch[k];
                    rail.SetTarget(k, tid);
                    if (!sector.TryGetLiving(tid, out var tv))
                    {
                        impacts[i, k] = 0;
                        continue;
                    }
                    bool hit = Lands(config.accuracy, tv);
                    impacts[i, k] = hit ? tid : 0;
                    if (k == 0)
                    {
                        Vector2 off = tv.Orbit.Position - ship;
                        rail.End = hit
                            ? (config.kind == WeaponKind.Missile ? tv.Orbit.Position : tv.Orbit.PredictPosition(config.travel))
                            : (tv.Orbit.PredictPosition(config.travel) + new Vector2(-off.y, off.x).normalized * 2.4f);
                    }
                }
            }
            for (int i = 0; i < sector.Count; i++)
                Rails[SlotCount + i].Age += dt;
        }

        private int CollectTargets(uint primary, Vector2 ship, float range, int maxTargets)
        {
            float rangeSq = range * range;
            int count = 0;

            void TryAdd(uint id)
            {
                if (id == 0 || count >= maxTargets) return;
                for (int k = 0; k < count; k++)
                    if (multiTargetScratch[k] == id) return;
                if (!sector.TryGetLiving(id, out var mob)) return;
                if ((mob.Orbit.Position - ship).sqrMagnitude > rangeSq) return;
                multiTargetScratch[count++] = id;
            }

            TryAdd(primary);
            if (maxTargets <= 1) return count;

            TryAdd(Target);
            for (int s = 0; s < SlotCount && count < maxTargets; s++)
                if (Rails[s].Armed) TryAdd(Rails[s].Target);

            if (count < maxTargets)
            {
                int fillStart = count;
                for (int m = 0; m < sector.Count; m++)
                {
                    var mob = sector[m];
                    if (mob.Defense.Armor <= 0) continue;
                    float dSq = (mob.Orbit.Position - ship).sqrMagnitude;
                    if (dSq > rangeSq) continue;
                    bool dup = false;
                    for (int k = 0; k < count; k++)
                        if (multiTargetScratch[k] == mob.Id) { dup = true; break; }
                    if (dup) continue;

                    if (count == maxTargets && dSq >= multiDistScratch[maxTargets - 1])
                        continue;
                    int j = count < maxTargets ? count++ : maxTargets - 1;
                    while (j > fillStart && multiDistScratch[j - 1] > dSq)
                    {
                        multiDistScratch[j] = multiDistScratch[j - 1];
                        multiTargetScratch[j] = multiTargetScratch[j - 1];
                        j--;
                    }
                    multiDistScratch[j] = dSq;
                    multiTargetScratch[j] = mob.Id;
                }
            }
            return count;
        }

        private bool Lands(float accuracy, SectorPatrols.Mob victim)
        {
            float evasion = victim.Wave != null ? victim.Definition.evasion * .01f : victim == sector[0] && firstMob != null ? firstMob.evasion * .01f : 0f;
            return random.NextDouble() < accuracy * (1f - evasion);
        }

        public event System.Action<SectorPatrols.Mob> Destroyed;

        private void Hit(uint id, int amount)
        {
            if (amount <= 0 || protectedArea) return;
            if (FindPlayer(id) is { } player)
            {
                if (!player.Protected) player.Combat.ShipDefense.Hit(amount);
                return;
            }
            if (!sector.TryGetLiving(id, out var victim)) return;
            victim.Defense.Hit(amount);
            victim.Orbit.ReactToHit();
            victim.Wave?.Alert(ShipId);
            if (sector.ScheduleRespawn(victim))
            {
                Destroyed?.Invoke(victim);
                return;
            }
            if (victim.Definition == null || victim.Definition.disposition != MobDisposition.Peaceful)
                victim.Aggro = ShipId;
        }

        public bool ShotVisible(int index)
        {
            ref var shot = ref Rails[SlotCount + index];
            return shot.Sequence > 0 && shot.Age < shot.Travel;
        }

        private MobDefinition firstMob;

        private bool protectedArea;

        public void Bind(SectorPatrols patrols, uint shipId, MobDefinition mob)
        {
            sector = patrols;
            Rails = new RailState[SlotCount + sector.Count];
            firstMob = mob;
            ShipId = shipId;
            Disengage();
        }

        public void SetProtected(bool active)
        {
            // При входе в безопасную зону лишь ставим огонь на паузу, не сбрасывая AUTO и выбранную цель.
            if (active && !protectedArea) HoldFire();
            protectedArea = active;
        }

        private void HoldFire()
        {
            ShotId = 0;
            ShotAge = 0;
            willHit = false;
            System.Array.Clear(impacts, 0, impacts.Length);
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
            System.Array.Clear(impacts, 0, impacts.Length);
            for (int i = 0; i < Rails.Length; i++)
                Rails[i] = new RailState { Retarget = Rails[i].Retarget };
        }

        public void Fire(Vector2 ship, Vector2 impact, uint target, float impactY = 0f)
        {
            if (protectedArea || (ShotId != 0 && ShotAge < interval))
                return;
            ShotId++;
            ShotAge = 0f;
            ShotOrigin = ship;
            shotTarget = target;
            willHit = target != 0 && (sector.TryGetLiving(target, out _) || FindPlayer(target) != null);
            ShotEnd = impact;
            ShotEndY = impactY;
        }
    }
}
