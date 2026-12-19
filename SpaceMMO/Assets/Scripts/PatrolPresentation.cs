using UnityEngine;

namespace SpaceMMO
{
    internal sealed class PatrolPresentation
    {
        private readonly Transform root;
        private readonly Transform[] firstModels, secondModels;
        private readonly DroneOrbit[] firstOrbits, secondOrbits;
        private bool customFirst;

        public PatrolPresentation(Transform parent, Transform first, Transform second, Transform indicator,
            DroneOrbit firstOrbit, DroneOrbit secondOrbit, Vector2[] centers)
        {
            root = new GameObject("Sector patrol models").transform;
            root.SetParent(parent, false);
            firstModels = new Transform[centers.Length];
            secondModels = new Transform[centers.Length];
            firstOrbits = new DroneOrbit[centers.Length];
            secondOrbits = new DroneOrbit[centers.Length];
            firstModels[0] = first;
            secondModels[0] = second;
            int indicatorIndex = indicator.GetSiblingIndex();
            for (int i = 0; i < centers.Length; i++)
            {
                Vector2 offset = centers[i] - centers[0];
                firstOrbits[i] = firstOrbit.At(firstOrbit.Center + offset);
                secondOrbits[i] = secondOrbit.At(secondOrbit.Center + offset);
                if (i == 0) continue;

                var firstModel = Object.Instantiate(first, root, true);
                if (indicator.parent == first)
                    firstModel.GetChild(indicatorIndex).gameObject.SetActive(false);
                var secondModel = Object.Instantiate(second, root, true);
                float scale = i < 3 ? 1f : i < 6 ? 1.35f : 1.75f;
                firstModel.localScale = first.localScale * scale;
                secondModel.localScale = second.localScale * scale;
                firstModels[i] = firstModel;
                secondModels[i] = secondModel;
            }
        }

        public int Count => firstModels.Length;

        public void ReplaceFirst(GameObject prefab, DroneOrbit orbit)
        {
            var template = firstModels[0];
            template.gameObject.SetActive(false);
            var point = orbit.Position;
            firstModels[0] = Object.Instantiate(prefab, new Vector3(point.x, template.position.y, point.y),
                prefab.transform.rotation, root).transform;
            firstOrbits[0] = orbit;
            customFirst = true;
        }

        public Transform First(int patrol) => firstModels[patrol];
        public Transform Second(int patrol) => secondModels[patrol];

        public void Draw(FlightSnapshot state, float activeBlend, float inactiveBlend)
        {
            for (int i = 0; i < firstModels.Length; i++)
            {
                bool active = i == state.Patrol;
                float blend = active ? activeBlend : inactiveBlend;
                Vector2 first = active ? state.DronePosition :
                    firstOrbits[i].PositionAt(state.SectorTime);
                Vector2 second = active ? state.ReserveDronePosition :
                    secondOrbits[i].PositionAt(state.SectorTime);
                if (i == 0 && customFirst)
                {
                    first = state.StartingPosition;
                    // The test prefab's sensor faces local -Z.
                    var facing = Quaternion.Euler(0, state.StartingHeading + 180f, 0);
                    firstModels[i].rotation = Quaternion.Slerp(firstModels[i].rotation, facing, blend);
                }
                DrawModel(firstModels[i], first, (state.PatrolAliveMask & (1u << (i * 2))) != 0, blend);
                DrawModel(secondModels[i], second, (state.PatrolAliveMask & (2u << (i * 2))) != 0, blend);
            }
        }

        private static void DrawModel(Transform model, Vector2 point, bool visible, float blend)
        {
            model.position = Vector3.Lerp(model.position, new Vector3(point.x, model.position.y, point.y), blend);
            if (model.gameObject.activeSelf != visible)
                model.gameObject.SetActive(visible);
        }

        public void Dispose() => Object.Destroy(root.gameObject);
    }
}
