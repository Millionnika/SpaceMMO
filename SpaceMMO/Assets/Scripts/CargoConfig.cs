using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Cargo")]
    public sealed class CargoConfig : ScriptableObject
    {
        public const int MaxSlots = 24;
        [Header("Station")]
        [Min(0)] public int initialCredits = 500;
        [Min(0)] public int experience = 25;
        [Range(1, 100)] public int resalePercent = 60;
        public ItemDefinition[] offers = System.Array.Empty<ItemDefinition>();
        [Range(1, MaxSlots)] public int slots = MaxSlots;
        [Range(1, 255)] public int scrapPerSlot = 5;
        [Min(1)] public int credits = 100;
        [Range(0, 100)] public int goldChance = 25;
        [Min(1)] public int minGold = 2;
        [Min(1)] public int maxGold = 5;
        [Min(1)] public int scrapPrice = 10;
        [Min(1)] public int buyPrice = 15;
        [Header("Shipyard")]
        [Min(0)] public float speedBonus = 2f;
        [Min(0)] public float accelerationBonus = 2f;
        [Min(1)] public int repairPerPoint = 1;
        [Min(0)] public float generatorSpeed = .5f;
        [Min(0)] public int generatorShield = 20;
        public int PurchasePrice => Mathf.Max(scrapPrice, buyPrice);
        private int configuredCapacity = -1;
        public int Capacity => configuredCapacity < 0 ? slots * scrapPerSlot : configuredCapacity;

        public void ConfigureHold(int capacity)
        {
            configuredCapacity = Mathf.Clamp(capacity, 0, slots * byte.MaxValue);
            scrapPerSlot = Mathf.Max(scrapPerSlot, Mathf.CeilToInt((float)Capacity / slots));
        }
    }
}
