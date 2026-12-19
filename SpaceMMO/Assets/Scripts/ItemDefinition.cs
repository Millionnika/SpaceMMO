using UnityEngine;

namespace SpaceMMO
{
    public enum ItemSlot : byte
    {
        [InspectorName("Без слота")] None,
        [InspectorName("Оружие")] Weapon,
        [InspectorName("Двигатель")] Engine,
        [InspectorName("Ускоритель")] Booster,
        [InspectorName("Щит")] Shield,
        [InspectorName("Общий")] General
    }

    public enum ItemCategory : byte
    {
        [InspectorName("Ресурс")] Resource,
        [InspectorName("Руда")] Ore,
        [InspectorName("Чертёж")] Blueprint,
        [InspectorName("Модуль")] Module,
        [InspectorName("Оружие")] Weapon
    }

    public enum ItemRarity : byte
    {
        [InspectorName("Обычный")] Common,
        [InspectorName("Необычный")] Uncommon,
        [InspectorName("Редкий")] Rare,
        [InspectorName("Эпический")] Epic,
        [InspectorName("Легендарный")] Legendary
    }

    [CreateAssetMenu(menuName = "SpaceMMO/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
        [Tooltip("Для снаряжения тип определяется слотом.")]
        [SerializeField] private ItemCategory cargoType;
        public ItemRarity rarity;
        [Tooltip("Максимум единиц в одной ячейке трюма.")]
        [SerializeField, Min(1)] private int stackLimit = 1;
        [Tooltip("Предмет, который можно изготовить по этому чертежу.")]
        [SerializeField] private ItemDefinition blueprintResult;

        public ItemCategory Category => slot switch
        {
            ItemSlot.Weapon => ItemCategory.Weapon,
            ItemSlot.None => cargoType,
            _ => ItemCategory.Module
        };
        public int StackLimit => slot == ItemSlot.None ? Mathf.Max(1, stackLimit) : 1;
        public ItemDefinition BlueprintResult => Category == ItemCategory.Blueprint ? blueprintResult : null;
        public Color RarityColor => rarity switch
        {
            ItemRarity.Uncommon => new Color32(97, 213, 122, 255),
            ItemRarity.Rare => new Color32(80, 168, 255, 255),
            ItemRarity.Epic => new Color32(200, 124, 255, 255),
            ItemRarity.Legendary => new Color32(255, 170, 55, 255),
            _ => new Color32(210, 220, 230, 255)
        };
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
