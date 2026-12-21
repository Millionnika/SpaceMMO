using System;

namespace SpaceMMO
{
    // One cargo cell. A transfer returns the amount actually moved.
    public sealed class ItemStack
    {
        public ItemDefinition Item { get; private set; }
        public int Count { get; private set; }

        public int Add(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0 || (Count > 0 && Item != item)) return 0;
            int accepted = Math.Min(amount, item.StackLimit - Count);
            if (accepted <= 0) return 0;
            Item = item;
            Count += accepted;
            return accepted;
        }

        public int Remove(int amount)
        {
            if (amount <= 0) return 0;
            int removed = Math.Min(amount, Count);
            Count -= removed;
            if (Count == 0) Item = null;
            return removed;
        }
    }
}
