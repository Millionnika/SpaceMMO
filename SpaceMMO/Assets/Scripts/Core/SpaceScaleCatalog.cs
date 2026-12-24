using UnityEngine;

namespace SpaceMMO
{
    public enum SpaceScaleClass { Drone, Fighter, Frigate, Cruiser, Battleship, Carrier, Asteroid, Gate, Station, Moon, Planet, Star }

    public static class SpaceScaleCatalog
    {
        public static float Radius(SpaceScaleClass kind) => kind switch
        {
            SpaceScaleClass.Drone => .6f, SpaceScaleClass.Fighter => 1.5f,
            SpaceScaleClass.Frigate => 2.5f, SpaceScaleClass.Cruiser => 5f,
            SpaceScaleClass.Battleship => 8f, SpaceScaleClass.Carrier => 14f,
            SpaceScaleClass.Asteroid => 4f, SpaceScaleClass.Gate => 10f,
            SpaceScaleClass.Station => 28f, SpaceScaleClass.Moon => 120f,
            SpaceScaleClass.Planet => 300f, SpaceScaleClass.Star => 900f,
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
