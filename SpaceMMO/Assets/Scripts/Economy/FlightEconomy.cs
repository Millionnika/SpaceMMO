using System;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class FlightAuthority
    {
        public PilotProfile Profile { get; private set; }
        internal Unity.Collections.FixedString64Bytes Nickname;
        public void LoadProfile(PilotProfile profile)
        {
            Profile = profile;
            var hold = profile.Restore(this);
            Engine = hold.engine ? ModuleState.Installed : ModuleState.Unowned;
            Booster = hold.booster ? ModuleState.Installed : ModuleState.Unowned;
            SpeedFitted = (byte)Mathf.Min(GeneratorSlots, hold.speed);
            ShieldFitted = (byte)Mathf.Min(GeneratorSlots - SpeedFitted, hold.shield);
            ApplyModules();
            for (int i = 0; i < Cargo.Weapons.Length; i++)
                Combat.Equip(i, Cargo.Goods[Cargo.Weapons[i]]?.weapon);
        }

        private void ApplyModules()
        {
            Combat.ShipDefense.SetShieldBonus(ShieldFitted * Yard.generatorShield);
            ApplyDrive();
        }

        public void Trade(ulong player, Deal deal, int index, ushort expected, bool stack)
        {
            if (!Docked || player != Pilot || player == NoPilot) return;
            if (player != HostPlayerId) { Cargo.Result = Receipt.OwnerOnly; Cargo.Revision++; return; }
            Cargo.Result = deal switch
            {
                Deal.Buy => Cargo.Buy(index),
                Deal.Sell => Cargo.Sell(index, expected, stack),
                Deal.Hull => Cargo.BuyHull(index),
                Deal.Install => Install(index, expected),
                Deal.RemoveWeapon => RemoveWeapon(index),
                Deal.RemoveModule => RemoveModule(index),
                // Keep the existing wire format. Weapon destination and cargo source share the index.
                Deal.InstallWeaponAt => Install(index % CargoConfig.MaxSlots, expected, index / CargoConfig.MaxSlots),
                Deal.RemoveWeaponAt => RemoveWeapon(index, expected),
                Deal.RemoveModuleAt => RemoveModule(index, expected),
                Deal.Repair => RepairArmor(),
                _ => Receipt.Unavailable
            };
            if (Cargo.Result is Receipt.Done or Receipt.ShipAdded) Cargo.Changed();
            else Cargo.Revision++;
        }

        private Receipt RepairArmor()
        {
            long cost = (long)Combat.ShipDefense.MissingArmor * Yard.repairPerPoint;
            if (cost <= 0) return Receipt.Unavailable;
            if (cost > Cargo.Credits) return Receipt.Funds;
            Cargo.Credits -= (int)cost;
            Combat.ShipDefense.Repair();
            return Receipt.Done;
        }

        private Receipt Install(int slot, ushort code, int destination = -1)
        {
            if ((uint)slot >= Yard.slots || code == 0 || Cargo.Items[slot] != code) return Receipt.Unavailable;
            var item = Cargo.Goods[code];
            if (destination >= 0 && (item.slot != ItemSlot.Weapon || !item.weapon)) return Receipt.Unavailable;
            int special = Cargo.Goods.Hulls[HullIndex].specialSlots;
            if (item.slot == ItemSlot.Weapon && item.weapon)
            {
                int i = destination >= 0 ? destination : Array.IndexOf(Cargo.Weapons, (ushort)0);
                if ((uint)i >= Cargo.Weapons.Length || Cargo.Weapons[i] != 0) return Receipt.NoSlot;
                Combat.Equip(i, item.weapon);
                Cargo.Weapons[i] = code;
            }
            else if (item.slot == ItemSlot.Engine && special > 0 && Engine != ModuleState.Installed)
                Engine = ModuleState.Installed;
            else if (item.slot == ItemSlot.Booster && special > 1 && Booster != ModuleState.Installed)
                Booster = ModuleState.Installed;
            else if (item.slot == ItemSlot.General && SpeedFitted + ShieldFitted < GeneratorSlots)
                SpeedFitted++;
            else if (item.slot == ItemSlot.Shield && SpeedFitted + ShieldFitted < GeneratorSlots)
                ShieldFitted++;
            else switch (item.id)
            {
                case "engine" when special > 0 && Engine != ModuleState.Installed: Engine = ModuleState.Installed; break;
                case "booster" when special > 1 && Booster != ModuleState.Installed: Booster = ModuleState.Installed; break;
                case "speed-gen" when SpeedFitted + ShieldFitted < GeneratorSlots: SpeedFitted++; break;
                case "shield-gen" when SpeedFitted + ShieldFitted < GeneratorSlots: ShieldFitted++; break;
                default: return Receipt.NoSlot;
            }
            Cargo.Remove(slot, 1);
            ApplyModules();
            return Receipt.Done;
        }

        private Receipt RemoveWeapon(int index, int destination = -1)
        {
            if ((uint)index >= Cargo.Weapons.Length || Cargo.Weapons[index] == 0) return Receipt.Unavailable;
            if (!Cargo.StoreOne(Cargo.Weapons[index], destination)) return Receipt.Full;
            Combat.Equip(index, null);
            Cargo.Weapons[index] = 0;
            return Receipt.Done;
        }

        private Receipt RemoveModule(int index, int destination = -1)
        {
            string id = index switch
            {
                0 when Engine == ModuleState.Installed => "engine",
                1 when Booster == ModuleState.Installed => "booster",
                2 when SpeedFitted > 0 => "speed-gen",
                3 when ShieldFitted > 0 => "shield-gen",
                _ => null
            };
            if (id == null) return Receipt.Unavailable;
            if (!Cargo.StoreOne(Cargo.Goods.Code(id), destination)) return Receipt.Full;
            switch (index)
            {
                case 0: Engine = ModuleState.Unowned; break;
                case 1: Booster = ModuleState.Unowned; break;
                case 2: SpeedFitted--; break;
                case 3: ShieldFitted--; break;
            }
            ApplyModules();
            return Receipt.Done;
        }
    }
}
