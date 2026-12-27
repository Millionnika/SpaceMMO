using System;
using UnityEngine;

namespace SpaceMMO
{
    public enum MobRank { [InspectorName("Обычный")] Normal, [InspectorName("Элитный")] Elite, [InspectorName("Босс")] Boss }
    public enum MobDisposition
    {
        [InspectorName("Агрессивный")] Aggressive,
        [InspectorName("Нейтральный")] Neutral,
        [InspectorName("Мирный")] Peaceful
    }
    public enum MobTactic
    {
        [InspectorName("Орбита")] Orbit,
        [InspectorName("Преследование")] Chase,
        [InspectorName("Держать дистанцию")] KeepDistance
    }

    [Serializable]
    public sealed class MobWeapon
    {
        public ItemDefinition item;
        [Min(1)] public int count = 1;
    }

    [Serializable]
    public sealed class LootEntry
    {
        public const int FullChance = 10000;
        public ItemDefinition item;
        [Min(1)] public int min = 1;
        [Min(1)] public int max = 1;
        [Range(0, FullChance)] public int chance = FullChance;

        // One independent roll per row, in hundredths of one percent.
        public int Roll(System.Random random)
        {
            if (item == null || min < 1 || max < min || chance <= 0 ||
                random.Next(FullChance) >= chance) return 0;
            return min == max ? min : min + random.Next(max - min + 1);
        }
    }

    public sealed class MobDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shipClass;
        [TextArea] public string description;
        public Sprite icon;
        public GameObject prefab;
        [Header("Масштаб")]
        [Tooltip("Класс размера для визуала и баланса.")]
        public SpaceScaleClass scaleClass = SpaceScaleClass.Corvette;
        [Tooltip("Радиус визуальной модели в единицах Unity (100 м). 0 — использовать стандартный радиус прототипа.")]
        [Min(0)] public float visualRadius = .6f;
        public string faction;
        [Min(1)] public int level = 1;
        public MobRank rank;
        [Min(1)] public int armor = 60;
        [Min(0)] public int shield = 40;
        [Min(0)] public float rechargeDelay = 5;
        [Min(0)] public float rechargePerSecond = 8;
        [Min(0)] public float speed = 5;
        [Min(0)] public float acceleration = 4;
        [Min(0)] public float turnRate = 130;
        [Range(0, 100)] public float evasion;
        public MobDisposition disposition;
        public MobTactic tactic;
        [Min(0)] public float detectionRange = 30;
        [Min(0)] public float pursuitRange = 80;
        [Min(0)] public float preferredRange = 12;
        [Range(0, 100)] public float fleeBelow;
        [Min(0)] public float damageMultiplier = 1;
        public MobWeapon[] weapons = Array.Empty<MobWeapon>();
        public RailgunConfig PrimaryGun => weapons.Length > 0 && weapons[0]?.item != null
            ? weapons[0].item.weapon : null;
        [Min(0)] public int experience;
        [Min(0)] public int credits = 100;
        public LootEntry[] loot = Array.Empty<LootEntry>();
    }
}
