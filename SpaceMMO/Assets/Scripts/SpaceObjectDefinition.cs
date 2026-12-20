using UnityEngine;

namespace SpaceMMO
{
    public enum SpaceObjectType { Station, Shipyard, Turret, Asteroid, Planet, Star, Mine, Colony, Gate, Beacon, Decoration, Custom }
    public enum Allegiance { Civilian, Pirate, Neutral }

    [CreateAssetMenu(menuName = "SpaceMMO/Space Object")]
    public sealed class SpaceObjectDefinition : ScriptableObject
    {
        public string id, displayName;
        [TextArea] public string description;
        public SpaceObjectType type;
        public Allegiance faction;
        public string customType;
        public GameObject prefab;
        public Sprite icon;
        [Min(.1f)] public float selectionRadius = 3;
        public bool showOnMap = true;
        public bool CanDock => type is SpaceObjectType.Station or SpaceObjectType.Shipyard;
        public bool Protected => CanDock && faction != Allegiance.Pirate;
    }
}
