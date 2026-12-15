using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Hull")]
    public sealed class HullDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        public string shipClass;
        [TextArea] public string description;
        public GameObject hullModel;
        [Min(0)] public int price;
        [Header("Flight")]
        [Min(0.1f)] public float maxSpeed = 8f;
        [Min(0.1f)] public float acceleration = 5f;
        [Min(0.1f)] public float braking = 9f;
        [Min(0.1f)] public float turnRate = 130f;
        [Min(0.05f)] public float arrivalRadius = 0.6f;
        [Header("Pilot view")]
        [Range(0f, 45f)] public float pilotPitchLimit = 45f;
        [Range(0f, 30f)] public float pilotBank = 12f;
        [Header("Defense")]
        [Min(1)] public int armor = 150;
        [Min(0)] public int shield;
        [Header("Slots")]
        [Min(0)] public int weaponSlots = 4;
        [Min(0)] public int generalSlots = 6;
        [Min(0)] public int specialSlots = 2;
        [Min(0)] public int missileSlots = 1;
        [Min(0)] public int upgradeSlots = 1;
        [Min(0)] public int controlledTurrets;
        [Min(0)] public int maxLockedTargets = 3;
        [Header("Cargo and crew")]
        [Min(0)] public int cargoCapacity = 400;
        [Min(1)] public int crewCapacity = 1;
    }
}
