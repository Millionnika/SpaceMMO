using UnityEngine;

namespace SpaceMMO
{
    public enum ItemSlot : byte { None, Weapon, Engine, Booster, Shield, General }

    [CreateAssetMenu(menuName = "SpaceMMO/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
        [Header("Trade")]
        public ItemSlot slot;
        [Min(0)] public int price;
        [Header("Modifiers")]
        public RailgunConfig weapon;
        [Min(0f)] public float speedBonus;
        [Min(0f)] public float accelerationBonus;
        [Min(0)] public int shieldBonus;
        [Min(0)] public int armorBonus;
    }
}
