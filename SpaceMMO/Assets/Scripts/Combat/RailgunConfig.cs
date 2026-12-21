using UnityEngine;

namespace SpaceMMO
{
    public enum WeaponFireMode : byte { Automatic, Manual }
    public enum WeaponKind : byte { Railgun, Missile }

    [CreateAssetMenu(menuName = "SpaceMMO/Medium Railgun")]
    public sealed class RailgunConfig : ScriptableObject
    {
        public WeaponKind kind = WeaponKind.Railgun;
        [Min(1)] public int damage = 8;
        [Min(1)] public float range = 16f;
        [Min(.1f)] public float reload = 1.8f;
        [Min(.1f)] public float travel = .55f;
        [Range(0, 1)] public float accuracy = .85f;
        [Header("Missile / Salvo")]
        [Range(1, 4)] public int salvoCount = 1;
        [Min(0f)] public float arcHeight;
        [Min(0f)] public float lateralSpread;
        public WeaponFireMode fireMode;
        [TextArea] public string bonusDescription;
        public AudioClip shotSound;
        public GameObject projectilePrefab;
        public GameObject muzzlePrefab;
        public GameObject impactPrefab;
        [Header("Weapon Mount Model")]
        [Tooltip("3D-модель орудия, устанавливаемая на корпус (правый борт / центр).")]
        public GameObject weaponPrefab;
        [Tooltip("Зеркальная 3D-модель орудия для левого борта (если не задана, используется Weapon Prefab).")]
        public GameObject mirroredWeaponPrefab;
        [Tooltip("Цвет трассера/вспышки выстрела.")]
        public Color projectileColor = new Color(0.45f, 0.96f, 1.0f, 1.0f);
        [Tooltip("Множитель толщины/длины трассера.")]
        [Min(0.25f)] public float projectileScale = 1f;
    }

    internal struct RailState
    {
        public uint Target;
        public bool Armed;
        public bool Retarget;
        public int Sequence;
        public float Age;
        public float Travel;
        public Vector2 Origin;
        public Vector2 End;
    }
}
