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
        [Range(1, 8)] public int salvoCount = 1;
        [Tooltip("Сколько целей оружие может поражать одновременно одним залпом (1 — одиночная турель, до 8 — многоцелевые ракеты).")]
        [Range(1, 8)] public int maxTargets = 1;
        [Min(0f)] public float arcHeight;
        [Min(0f)] public float lateralSpread;
        public WeaponFireMode fireMode;

        public int EffectiveMaxTargets => kind == WeaponKind.Missile
            ? Mathf.Clamp(Mathf.Max(maxTargets, 8), 1, RailState.MaxMultiTargets)
            : Mathf.Clamp(maxTargets, 1, RailState.MaxMultiTargets);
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
        public const int MaxMultiTargets = 8;

        public uint Target;
        public uint Multi0, Multi1, Multi2, Multi3, Multi4, Multi5, Multi6;
        public bool Armed;
        public bool Retarget;
        public int Sequence;
        public float Age;
        public float Travel;
        public Vector2 Origin;
        public Vector2 End;

        public uint GetTarget(int index) => index switch
        {
            0 => Target,
            1 => Multi0,
            2 => Multi1,
            3 => Multi2,
            4 => Multi3,
            5 => Multi4,
            6 => Multi5,
            7 => Multi6,
            _ => 0
        };

        public void SetTarget(int index, uint value)
        {
            switch (index)
            {
                case 0: Target = value; break;
                case 1: Multi0 = value; break;
                case 2: Multi1 = value; break;
                case 3: Multi2 = value; break;
                case 4: Multi3 = value; break;
                case 5: Multi4 = value; break;
                case 6: Multi5 = value; break;
                case 7: Multi6 = value; break;
            }
        }

        public void ClearExtraTargets()
        {
            Multi0 = Multi1 = Multi2 = Multi3 = Multi4 = Multi5 = Multi6 = 0;
        }
    }
}
