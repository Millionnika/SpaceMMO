using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    internal enum Deal : byte { Buy, Sell, Hull, Install, RemoveWeapon, RemoveModule, Repair, InstallWeaponAt, RemoveWeaponAt, RemoveModuleAt }
    internal enum Receipt : byte { None, Done, Funds, Full, AlreadyOwned, NoSlot, Unavailable, ShipAdded, OwnerOnly }

    internal sealed class Goods
    {
        private readonly List<ItemDefinition> items = new() { null };
        private readonly Dictionary<string,ushort> ids = new();
        public readonly CargoConfig Config;
        public readonly HullDefinition[] Hulls;
        public Goods(CargoConfig config, HullDefinition[] hulls, MobDefinition mob, SectorDefinition sector = null)
        {
            Config = config;
            Hulls = hulls;
            foreach (var item in config.offers) Register(item);
            foreach (var h in hulls)
                if (h.startingWeapons != null) foreach (var item in h.startingWeapons) Register(item);
            if (mob != null) foreach (var entry in mob.loot) Register(entry?.item);
            var visited = new HashSet<SectorDefinition>();
            RegisterSector(sector);

            void RegisterSector(SectorDefinition card)
            {
                if (!card || !visited.Add(card)) return;
                foreach (var group in card.spawns.groups)
                    foreach (var member in group.members)
                        if (member.mob)
                            foreach (var entry in member.mob.loot) Register(entry?.item);
                foreach (var point in card.points)
                    if (point.definition && point.definition.type == SpaceObjectType.Gate)
                        RegisterSector(point.destinationSector);
            }
        }
        private void Register(ItemDefinition item)
        {
            if (!item || string.IsNullOrEmpty(item.id)) return;
            if (ids.TryGetValue(item.id, out var existing))
            {
                if (items[existing] != item) throw new InvalidOperationException("Duplicate item ID " + item.id);
                return;
            }
            ids.Add(item.id, checked((ushort)items.Count));
            items.Add(item);
        }
        public ItemDefinition this[int code] => (uint)code < items.Count ? items[code] : null;
        public ushort Code(string id) => id != null && ids.TryGetValue(id, out var code) ? code : (ushort)0;
        public int SellPrice(ItemDefinition item) => item.id == "scrap" ? Config.scrapPrice :
            Mathf.Max(1, (int)((long)item.price * Config.resalePercent / 100));
        public int Price(ItemDefinition item) => item.id == "scrap" ? Config.PurchasePrice : item.price;
    }

    internal sealed class ShipCargo
    {
        private readonly CargoConfig config;
        private readonly System.Random random = new();
        public Goods Goods { get; private set; }
        public int Credits, Gold, Experience, Used, Missed;
        public readonly byte[] Slots = new byte[CargoConfig.MaxSlots];
        public readonly ushort[] Items = new ushort[CargoConfig.MaxSlots];
        public ushort[] Weapons;
        public bool[] Owned;
        public Receipt Result;
        public int Revision;
        public bool Dirty;
        public ShipCargo(CargoConfig config) { this.config = config; Credits = config.initialCredits; }

        public void Initialize(Goods goods, int hull, int guns)
        {
            Goods = goods;
            Owned = new bool[goods.Hulls.Length];
            Owned[0] = true;
            Weapons = new ushort[guns];
            var loadout = goods.Hulls[hull].startingWeapons;
            for (int i = 0; i < guns && i < (loadout?.Length ?? 0); i++)
                Weapons[i] = goods.Code(loadout[i]?.id);
        }

        public void Changed() { Dirty = true; Revision++; }

        public void Collect(MobDefinition mob)
        {
            Result = Receipt.None;
            Credits = Sum(Credits, mob ? mob.credits : config.credits);
            Experience = Sum(Experience, mob ? mob.experience : config.experience);
            if (random.Next(100) < config.goldChance)
                Gold = Sum(Gold, random.Next(config.minGold, Mathf.Max(config.minGold, config.maxGold) + 1));
            Missed = 0;
            if (Goods != null)
            {
                if (mob == null)
                {
                    Missed = Add(Goods.Code("scrap"), 1);
                }
                else
                {
                    foreach (var drop in mob.loot)
                    {
                        int count = drop?.Roll(random) ?? 0;
                        if (count > 0) Missed = Sum(Missed, Add(Goods.Code(drop.item.id), count));
                    }
                }
                // Шанс выпадения модуля или вооружения из сбитого корабля (как лут модулей в Roguelike).
                if (random.Next(100) < 35 && config.offers != null && config.offers.Length > 0)
                {
                    int start = random.Next(config.offers.Length);
                    for (int k = 0; k < config.offers.Length; k++)
                    {
                        var offer = config.offers[(start + k) % config.offers.Length];
                        if (offer != null && offer.slot != ItemSlot.None)
                        {
                            Missed = Sum(Missed, Add(Goods.Code(offer.id), 1));
                            break;
                        }
                    }
                }
            }
            Changed();
        }

        private static int Sum(int a, int b) => (int)Math.Min(int.MaxValue, (long)a + Math.Max(0,b));
        private int Limit(ushort code) => Goods[code].id == "scrap" ? config.scrapPerSlot : Mathf.Min(255, Goods[code].StackLimit);

        // Fill existing stacks before opening new ones. Return the part that did not fit.
        public bool StoreOne(ushort code, int destination)
        {
            if (destination == -1) return Add(code, 1) == 0;
            if ((uint)destination >= config.slots || !Goods[code] || Used >= config.Capacity ||
                (Items[destination] != 0 && Items[destination] != code) || Slots[destination] >= Limit(code))
                return false;
            Items[destination] = code;
            Slots[destination]++;
            Used++;
            return true;
        }

        public int Add(ushort code, int count)
        {
            if (!Goods[code]) return count;
            int limit = Limit(code);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < config.slots && count > 0 && Used < config.Capacity; i++)
            {
                if (Items[i] != (pass == 0 ? code : 0)) continue;
                int take = Math.Min(Math.Min(limit - Slots[i], config.Capacity - Used), count);
                if (take <= 0) continue;
                Items[i] = code;
                Slots[i] += (byte)take;
                Used += take;
                count -= take;
            }
            return count;
        }

        public void Remove(int slot, int count)
        {
            Slots[slot] -= (byte)count;
            if (Slots[slot] == 0) Items[slot] = 0;
            Used -= count;
        }

        public Receipt Buy(int index)
        {
            if ((uint)index >= config.offers.Length) return Receipt.Unavailable;
            var item = config.offers[index];
            if (!item) return Receipt.Unavailable;
            int price = Goods.Price(item);
            if (price <= 0) return Receipt.Unavailable;
            if (Credits < price) return Receipt.Funds;
            if (Add(Goods.Code(item.id), 1) != 0) return Receipt.Full;
            Credits -= price;
            return Receipt.Done;
        }

        public Receipt BuyHull(int index)
        {
            if ((uint)index >= Owned.Length) return Receipt.Unavailable;
            if (Owned[index]) return Receipt.AlreadyOwned;
            int price = Goods.Hulls[index].price;
            if (price <= 0) return Receipt.Unavailable;
            if (Credits < price) return Receipt.Funds;
            Credits -= price;
            Owned[index] = true;
            return Receipt.ShipAdded;
        }

        public Receipt Sell(int slot, ushort expected, bool stack)
        {
            if ((uint)slot >= config.slots || expected == 0 || Items[slot] != expected) return Receipt.Unavailable;
            int count = stack ? Slots[slot] : 1;
            long total = (long)Goods.SellPrice(Goods[expected]) * count;
            if (total > int.MaxValue - Credits) return Receipt.Unavailable;
            Credits += (int)total;
            Remove(slot, count);
            return Receipt.Done;
        }

        public void Move(int from, int to)
        {
            if ((uint)from >= config.slots || (uint)to >= config.slots || from == to || Slots[from] == 0) return;
            if (Items[from] == Items[to] && Slots[to] < Limit(Items[to]))
            {
                int count = Math.Min(Slots[from], Limit(Items[to]) - Slots[to]);
                Slots[to] += (byte)count;
                Slots[from] -= (byte)count;
                if (Slots[from] == 0) Items[from] = 0;
            }
            else
            {
                (Items[from], Items[to]) = (Items[to], Items[from]);
                (Slots[from], Slots[to]) = (Slots[to], Slots[from]);
            }
            Result = Receipt.None;
            Changed();
        }
    }
}
