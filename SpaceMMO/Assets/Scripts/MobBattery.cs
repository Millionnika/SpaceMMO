using System;
using UnityEngine;

namespace SpaceMMO
{
    // One cooldown and one pending volley per group. Each barrel rolls independently.
    internal sealed class MobBattery
    {
        private struct Bank
        {
            public RailgunConfig Gun;
            public int Count, Damage;
            public float ReadyAt, ImpactAt;
            public uint Target;
        }

        private readonly Bank[] banks;
        private readonly float multiplier;
        public float MaxRange { get; }
        private int sequence;

        public MobBattery(MobDefinition definition, RailgunConfig fallback)
        {
            multiplier = definition == null ? 1f : definition.damageMultiplier;
            banks = new Bank[definition == null ? 1 : definition.weapons.Length];
            for (int i = 0; i < banks.Length; i++)
            {
                var mount = definition == null ? null : definition.weapons[i];
                var gun = definition == null ? fallback : mount?.item != null ? mount.item.weapon : null;
                if (gun == null) continue;
                banks[i].Gun = gun;
                banks[i].Count = mount == null ? 1 : mount.count;
                MaxRange = Mathf.Max(MaxRange, gun.range);
            }
        }

        public void Reset()
        {
            for (int i = 0; i < banks.Length; i++)
            {
                banks[i].Target = 0;
                banks[i].ReadyAt = 0;
            }
        }

        public void Step(float time, int index, Vector2 origin, FlightAuthority target,
            System.Collections.Generic.IReadOnlyList<FlightAuthority> fleet, System.Random random)
        {
            for (int i = 0; i < banks.Length; i++)
            {
                ref var bank = ref banks[i];
                var gun = bank.Gun;
                if (gun == null) continue;
                if (bank.Target != 0 && time >= bank.ImpactAt)
                {
                    for (int j = 0; j < fleet.Count; j++)
                        if (fleet[j].ShipId == bank.Target && !fleet[j].Protected)
                            fleet[j].Combat.ShipDefense.Hit(bank.Damage);
                    bank.Target = 0;
                }
                if (target == null || time < bank.ReadyAt) continue;
                Vector2 offset = target.Ship.Position - origin;
                if (offset.sqrMagnitude > gun.range * gun.range) continue;
                int hits = 0;
                for (int k = 0; k < bank.Count; k++)
                    if (random.NextDouble() < gun.accuracy) hits++;
                bank.Damage = Mathf.RoundToInt(gun.damage * multiplier * hits);
                bank.ImpactAt = time + gun.travel;
                bank.ReadyAt = time + Mathf.Max(gun.reload, gun.travel);
                bank.Target = hits > 0 ? target.ShipId : 0;
                // The prototype displays one tracer per attacking ship.
                var combat = target.Combat;
                ref var tracer = ref combat.Rails[combat.SlotCount + index];
                tracer.Sequence = ++sequence;
                tracer.Age = 0;
                tracer.Origin = origin;
                tracer.Target = bank.Target;
                tracer.End = target.Ship.Position + new Vector2(-offset.y,offset.x).normalized * 2f;
                tracer.Travel = gun.travel;
            }
        }
    }
}
