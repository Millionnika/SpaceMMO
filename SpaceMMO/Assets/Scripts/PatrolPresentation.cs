using UnityEngine;

namespace SpaceMMO
{
    internal sealed class PatrolPresentation
    {
        private readonly Transform root;
        private readonly Transform[] firstModels, secondModels;
        private readonly uint[] lastIds;
        private readonly float[] prevYaw, prevY;
        private readonly GameObject explosionPrefab;
        private bool customFirst;

        public PatrolPresentation(Transform parent, Transform first, Transform second, Transform indicator,
            Vector2[] centers, GameObject explosionPrefab = null)
        {
            this.explosionPrefab = explosionPrefab;
            root = new GameObject("Sector patrol models").transform;
            root.SetParent(parent, false);
            firstModels = new Transform[centers.Length];
            secondModels = new Transform[centers.Length];
            lastIds = new uint[centers.Length * 2];
            prevYaw = new float[centers.Length * 2];
            prevY = new float[centers.Length * 2];
            firstModels[0] = first;
            secondModels[0] = second;
            int indicatorIndex = indicator.GetSiblingIndex();
            for (int i = 0; i < centers.Length; i++)
            {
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

        public void ReplaceFirst(GameObject prefab)
        {
            var template = firstModels[0];
            template.gameObject.SetActive(false);
            var point = template.position;
            firstModels[0] = Object.Instantiate(prefab, point,
                prefab.transform.rotation, root).transform;
            customFirst = true;
        }

        public Transform First(int patrol) => firstModels[patrol];
        public Transform Second(int patrol) => secondModels[patrol];

        public Transform Model(int index) => index % 2 == 0 ? First(index / 2) : Second(index / 2);

        public void Draw(in FlightSnapshot state, float blend)
        {
            var mobs = state.Contacts.Mobs;
            for (int i = 0; i < mobs.Length; i++)
            {
                ref var mob = ref mobs[i];
                var model = Model(i);
                bool alive = mob.Id != 0;
                if (lastIds[i] != 0 && !alive && explosionPrefab)
                    ExplosionEffect.Spawn(explosionPrefab, model.position, i < 6 ? .85f : i < 12 ? 1.1f : 1.4f);
                if (model.gameObject.activeSelf != alive) model.gameObject.SetActive(alive);
                float t = lastIds[i] == mob.Id ? blend : 1f;
                lastIds[i] = mob.Id;
                if (!alive) continue;
                float yaw = mob.Heading + (i == 0 && customFirst ? 180f : 0f);
                float dt = Mathf.Max(Time.deltaTime, .001f);
                float yawRate = Mathf.DeltaAngle(prevYaw[i], yaw) / dt;
                float climbRate = (mob.Altitude - prevY[i]) / dt;
                prevYaw[i] = yaw;
                prevY[i] = mob.Altitude;
                float bank = Mathf.Clamp(-yawRate * .22f, -26f, 26f);
                float pitch = Mathf.Clamp(-climbRate * 8f, -18f, 18f);
                var point = new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);
                model.SetPositionAndRotation(Vector3.Lerp(model.position, point, t),
                    Quaternion.Slerp(model.rotation, Quaternion.Euler(pitch, yaw, bank), t));
            }
        }

        public void Dispose() => Object.Destroy(root.gameObject);
    }
}
