using UnityEngine;

namespace SpaceMMO
{
    // Serialized values preserve the dimensions of existing cards.
    public enum SpaceScaleClass
    {
        SmallDrone = 15, Drone = 13, Fighter = 16, Corvette = 0, Frigate = 1, Destroyer = 2,
        Cruiser = 3, Battleship = 4, Carrier = 5, Dreadnought = 12,
        Asteroid = 6, Gate = 7, Station = 8, Moon = 9, Planet = 10, Star = 11, Nebula = 14
    }

    public static class ShipClassCatalog
    {
        public static readonly string[] Names =
        {
            "Малый дрон", "Дрон", "Истребитель", "Корвет", "Фрегат", "Эсминец",
            "Крейсер", "Линкор", "Авианосец", "Дредноут", "Другое"
        };

        public static int Other => Names.Length - 1;

        public static int Index(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return Other;
            for (int i = 0; i < Other; i++)
            {
                if (string.Equals(value, Names[i], System.StringComparison.OrdinalIgnoreCase) ||
                    value.EndsWith(" " + Names[i], System.StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return Other;
        }
    }

    public static class SpaceScaleCatalog
    {
        public static float Radius(SpaceScaleClass kind) => kind switch
        {
            SpaceScaleClass.SmallDrone => .05f, SpaceScaleClass.Drone => .15f,
            SpaceScaleClass.Fighter => .3f, SpaceScaleClass.Corvette => .6f,
            SpaceScaleClass.Frigate => 1.5f, SpaceScaleClass.Destroyer => 2.5f,
            SpaceScaleClass.Cruiser => 5f,
            SpaceScaleClass.Battleship => 8f, SpaceScaleClass.Carrier => 14f,
            SpaceScaleClass.Asteroid => 4f, SpaceScaleClass.Gate => 10f,
            SpaceScaleClass.Station => 28f, SpaceScaleClass.Moon => 120f,
            SpaceScaleClass.Planet => 300f, SpaceScaleClass.Star => 900f,
            SpaceScaleClass.Dreadnought => 20f, SpaceScaleClass.Nebula => 40f,
            _ => 1f
        };

        public static float FitToRadius(Transform root, float targetRadius)
        {
            float scale = ScaleForRadius(root, targetRadius);
            if (root) root.localScale *= scale;
            return scale;
        }

        public static float ScaleForRadius(Transform root, float targetRadius)
        {
            if (!root || targetRadius <= 0) return 1f;
            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool found = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            float current = found ? Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) : 0f;
            if (current < .001f) return 1f;
            return targetRadius / current;
        }
    }
}
