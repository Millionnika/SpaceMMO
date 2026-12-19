using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Cargo")]
    public sealed class CargoConfig : ScriptableObject
    {
        public const int MaxSlots = 24;
        [Range(1, MaxSlots)] public int slots = MaxSlots;
        [Range(1, 255)] public int scrapPerSlot = 5;
        [Min(1)] public int credits = 100;
        [Range(0, 100)] public int goldChance = 25;
        [Min(1)] public int minGold = 2;
        [Min(1)] public int maxGold = 5;
        [Min(1)] public int scrapPrice = 10;
        [Min(1)] public int buyPrice = 15;
        [Header("Shipyard")]
        [Min(1)] public int enginePrice = 300;
        [Min(0)] public float speedBonus = 2f;
        [Min(1)] public int boosterPrice = 200;
        [Min(0)] public float accelerationBonus = 2f;
        [Min(1)] public int repairPerPoint = 1;
        [Min(1)] public int speedGeneratorPrice = 150;
        [Min(0)] public float generatorSpeed = .5f;
        [Min(1)] public int shieldGeneratorPrice = 150;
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

    internal sealed class ShipCargo
    {
        private readonly CargoConfig config;
        private readonly System.Random random = new System.Random();
        public int Credits { get; private set; }
        public int Gold { get; private set; }
        public readonly byte[] Slots = new byte[CargoConfig.MaxSlots];
        public int Scrap { get; private set; }

        public ShipCargo(CargoConfig config) => this.config = config;

        public void Collect(int? creditReward = null)
        {
            Credits += creditReward ?? config.credits;
            if (random.Next(100) < config.goldChance)
                Gold += random.Next(config.minGold, Mathf.Max(config.minGold, config.maxGold) + 1);
            AddScrap();
        }

        public bool Spend(int price)
        {
            if (price <= 0 || Credits < price) return false;
            Credits -= price;
            return true;
        }

        public void BuyScrap(int count)
        {
            if (count < 1 || count > config.Capacity - Scrap || count > Credits / config.PurchasePrice) return;
            Credits -= count * config.PurchasePrice;
            for (int i = 0; i < count; i++) AddScrap();
        }

        private void AddScrap()
        {
            if (Scrap >= config.Capacity) return;
            int empty = -1;
            for (int i = 0; i < config.slots; i++)
            {
                if (Slots[i] == 0 && empty < 0) empty = i;
                if (Slots[i] == 0 || Slots[i] >= config.scrapPerSlot) continue;
                Slots[i]++;
                Scrap++;
                return;
            }
            if (empty < 0) return;
            Slots[empty] = 1;
            Scrap++;
        }

        public void SellScrap()
        {
            Credits += Scrap * config.scrapPrice;
            Scrap = 0;
            System.Array.Clear(Slots, 0, Slots.Length);
        }

        public void Move(int from, int to)
        {
            if ((uint)from >= config.slots || (uint)to >= config.slots || from == to || Slots[from] == 0)
                return;
            if (Slots[to] == config.scrapPerSlot)
            {
                (Slots[from], Slots[to]) = (Slots[to], Slots[from]);
                return;
            }
            int amount = Mathf.Min(Slots[from], config.scrapPerSlot - Slots[to]);
            Slots[from] -= (byte)amount;
            Slots[to] += (byte)amount;
        }
    }
}
