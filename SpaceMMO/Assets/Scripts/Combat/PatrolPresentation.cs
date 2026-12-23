using UnityEngine;

namespace SpaceMMO
{
    internal sealed class PatrolPresentation
    {
        private readonly Transform root;
        private readonly ArrivalView[] arrivals;
        private readonly Transform[] firstModels, secondModels;
        private readonly ShipShieldEffect[] shields;
        private readonly int[] maxShields;
        private readonly ShipLod[] lods;
        private readonly float[] modelRadii;
        private readonly uint[] lastIds;
        private readonly float[] prevYaw, prevY, smoothYawRate, smoothClimbRate;
        private readonly Vector3[] prevTickPos, currTickPos;
        private readonly float[] prevTickYaw, currTickYaw;
        private readonly uint[] tickIds;
        private bool hasTickInterp;
        private readonly GameObject explosionPrefab;

        public PatrolPresentation(Transform parent, Transform first, Transform second, Transform indicator,
            Vector2[] centers, GameObject explosionPrefab = null, DefenseConfig[] patrolTypes = null, DefenseConfig firstDefense = null,
            GameObject[] variantPrefabs = null, SpawnLayout layout = null)
        {
            this.explosionPrefab = explosionPrefab;
            root = new GameObject("Sector patrol models").transform;
            root.SetParent(parent, false);
            firstModels = new Transform[centers.Length];
            secondModels = new Transform[centers.Length];
            int total = centers.Length * 2;
            shields = new ShipShieldEffect[total];
            maxShields = new int[total];
            modelRadii = new float[total];
            lods = new ShipLod[total];
            lastIds = new uint[total];
            prevYaw = new float[total];
            prevY = new float[total];
            smoothYawRate = new float[total];
            smoothClimbRate = new float[total];
            prevTickPos = new Vector3[total];
            currTickPos = new Vector3[total];
            prevTickYaw = new float[total];
            currTickYaw = new float[total];
            tickIds = new uint[total];
            arrivals = new ArrivalView[total];
            if (layout != null && layout.Legacy == 0)
            {
                first.gameObject.SetActive(false);
                second.gameObject.SetActive(false);
            }
            else
            {
                firstModels[0] = first;

                GameObject secondZero = variantPrefabs != null && variantPrefabs.Length > 1 ? variantPrefabs[1] : null;
                if (secondZero != null)
                {
                    second.gameObject.SetActive(false);
                    secondModels[0] = InstantiateNormalizedVariant(secondZero, second.position, root, 1.55f);
                }
                else
                {
                    secondModels[0] = second;
                }

                int indicatorIndex = indicator != null && indicator.parent == first ? indicator.GetSiblingIndex() : -1;
                for (int i = 1; i < (layout?.Legacy / 2 ?? centers.Length); i++)
                {
                    int vLen = variantPrefabs != null ? variantPrefabs.Length : 0;
                    GameObject customA = vLen > 0 ? variantPrefabs[(i * 2) % vLen] : null;
                    if (customA == null && vLen > 1) customA = variantPrefabs[1];
                    GameObject customB = vLen > 0 ? variantPrefabs[(i * 2 + 1) % vLen] : null;
                    if (customB == null && vLen > 1) customB = variantPrefabs[1];
                    int tier = i * 3 / (layout?.Legacy / 2 ?? centers.Length);
                    float targetRadius = tier == 0 ? 1.55f : tier == 1 ? 2.05f : 2.75f;
                    float fallbackScale = tier == 0 ? 1f : tier == 1 ? 1.35f : 1.75f;

                    Transform firstModel;
                    if (customA != null)
                        firstModel = InstantiateNormalizedVariant(customA, first.position, root, targetRadius);
                    else
                    {
                        firstModel = Object.Instantiate(first, root, true);
                        firstModel.localScale = first.localScale * fallbackScale;
                        if (indicatorIndex >= 0 && indicatorIndex < firstModel.childCount)
                            firstModel.GetChild(indicatorIndex).gameObject.SetActive(false);
                    }

                    Transform secondModel;
                    if (customB != null)
                        secondModel = InstantiateNormalizedVariant(customB, second.position, root, targetRadius);
                    else
                    {
                        secondModel = Object.Instantiate(second, root, true);
                        secondModel.localScale = second.localScale * fallbackScale;
                    }

                    firstModels[i] = firstModel;
                    secondModels[i] = secondModel;
                }

            }
            for (int i = layout?.Legacy ?? total; i < total; i++)
            {
                var card = layout.Cards[i];
                var model = card ? InstantiateMob(card, Vector3.zero, root)
                    : new GameObject("Unused contact").transform;
                model.SetParent(root, true);
                model.gameObject.SetActive(false);
                if (i % 2 == 0) firstModels[i / 2] = model;
                else secondModels[i / 2] = model;
                if (card && layout.Groups[i].LeadTime > 0)
                    arrivals[i] = new ArrivalView(layout.Groups[i], root);
            }
            for (int i = 0; i < total; i++)
            {
                int sh = i == 0 && firstDefense != null ? firstDefense.shield
                    : patrolTypes != null && (i / 2) < patrolTypes.Length && patrolTypes[i / 2] != null ? patrolTypes[i / 2].shield : 40;
                if (layout != null && layout.Stats[i]) sh = layout.Stats[i].shield;
                maxShields[i] = Mathf.Max(1, sh);
                var mdl = Model(i);
                modelRadii[i] = ComputeVisualRadius(mdl);
                lods[i] = new ShipLod(mdl);
                shields[i] = ShipShieldEffect.Attach(mdl, hostile: true, sh);
            }
        }

        private static float ComputeVisualRadius(Transform model)
        {
            if (model == null) return 1.55f;
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.name == "Energy Shield") continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return hasBounds ? Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) : 1.55f;
        }

        /// <summary>Масштаб кольца выделения (локальный радиус Target Lock = 1.25) с запасом поверх корпуса и щита.</summary>
        public float IndicatorScale(int index)
        {
            float r = index >= 0 && index < modelRadii.Length ? modelRadii[index] : 1.55f;
            return r * 1.48f / 1.25f;
        }

        private static Transform InstantiateMob(MobDefinition card, Vector3 position, Transform parent)
        {
            float radius = card.visualRadius > 0f ? card.visualRadius : 1.55f;
            return InstantiateNormalizedVariant(card.prefab, position, parent, radius);
        }

        private static Transform InstantiateNormalizedVariant(GameObject prefab, Vector3 position, Transform parent, float targetRadius)
        {
            Transform model = Object.Instantiate(prefab, position, Quaternion.identity, parent).transform;
            foreach (var col in model.GetComponentsInChildren<Collider>(true))
                Object.Destroy(col);

            SpaceScaleCatalog.FitToRadius(model, targetRadius);
            return model;
        }

        public int Count => firstModels.Length;

        public void ReplaceFirst(MobDefinition card, int shield = 40)
        {
            var template = firstModels[0];
            template.gameObject.SetActive(false);
            firstModels[0] = InstantiateMob(card, template.position, root);
            maxShields[0] = Mathf.Max(1, shield);
            modelRadii[0] = ComputeVisualRadius(firstModels[0]);
            lods[0] = new ShipLod(firstModels[0]);
            shields[0] = ShipShieldEffect.Attach(firstModels[0], hostile: true, shield);
        }

        public Transform First(int patrol) => firstModels[patrol];
        public Transform Second(int patrol) => secondModels[patrol];

        public Transform Model(int index) => index % 2 == 0 ? First(index / 2) : Second(index / 2);

        public void CaptureTick(in FlightSnapshot state)
        {
            var mobs = state.Contacts.Mobs;
            if (mobs == null) return;
            for (int i = 0; i < mobs.Length && i < currTickPos.Length; i++)
            {
                ref var mob = ref mobs[i];
                var p = new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);
                if (!hasTickInterp || tickIds[i] != mob.Id || mob.Id == 0)
                {
                    prevTickPos[i] = p;
                    currTickPos[i] = p;
                    prevTickYaw[i] = mob.Heading;
                    currTickYaw[i] = mob.Heading;
                    tickIds[i] = mob.Id;
                }
                else
                {
                    prevTickPos[i] = currTickPos[i];
                    prevTickYaw[i] = currTickYaw[i];
                    currTickPos[i] = p;
                    currTickYaw[i] = mob.Heading;
                }
            }
            hasTickInterp = true;
        }

        public void Draw(in FlightSnapshot state, float blend, float tickAlpha, Vector2 shieldFade, in ShipProjection projection)
        {
            var mobs = state.Contacts.Mobs;
            float dt = Mathf.Max(Time.deltaTime, .001f);
            float rateBlend = 1f - Mathf.Exp(-5.5f * dt);
            float rotBlend = 1f - Mathf.Exp(-8.5f * dt);
            Vector3 playerPos = new Vector3(state.Position.x, state.Altitude, state.Position.y);
            float fadeStart = Mathf.Max(0f, shieldFade.x);
            float fadeEnd = Mathf.Max(fadeStart + .01f, shieldFade.y);

            for (int i = 0; i < mobs.Length; i++)
            {
                ref var mob = ref mobs[i];
                var model = Model(i);
                arrivals[i]?.Draw(mob.Position, mob.ArrivalLeft);
                bool alive = mob.Id != 0;
                if (lastIds[i] != 0 && !alive && explosionPrefab)
                {
                    int exTier = i * 3 / Mathf.Max(1, mobs.Length);
                    ExplosionEffect.Spawn(explosionPrefab, model.position, exTier == 0 ? .85f : exTier == 1 ? 1.1f : 1.4f);
                }
                if (model.gameObject.activeSelf != alive) model.gameObject.SetActive(alive);
                bool sameId = lastIds[i] == mob.Id;
                float t = sameId ? blend : 1f;
                lastIds[i] = mob.Id;
                if (!alive)
                {
                    if (shields[i] != null) shields[i].Sync(0, maxShields[i]);
                    continue;
                }

                float yaw = hasTickInterp && tickIds[i] == mob.Id
                    ? Mathf.LerpAngle(prevTickYaw[i], currTickYaw[i], tickAlpha)
                    : mob.Heading;
                if (!sameId)
                {
                    prevYaw[i] = yaw;
                    prevY[i] = mob.Altitude;
                    smoothYawRate[i] = 0f;
                    smoothClimbRate[i] = 0f;
                }

                var point = hasTickInterp && tickIds[i] == mob.Id
                    ? Vector3.Lerp(prevTickPos[i], currTickPos[i], tickAlpha)
                    : new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);

                // Сглаживаем угловую скорость и крен по интерполированному курсу.
                float deltaYaw = Mathf.DeltaAngle(prevYaw[i], yaw);
                float deltaY = point.y - prevY[i];
                prevYaw[i] = yaw;
                prevY[i] = point.y;
                if (Mathf.Abs(deltaYaw) > .001f)
                    smoothYawRate[i] = Mathf.Lerp(smoothYawRate[i], deltaYaw / dt, rateBlend);
                else
                    smoothYawRate[i] = Mathf.Lerp(smoothYawRate[i], 0f, rateBlend * .35f);

                if (Mathf.Abs(deltaY) > .0002f)
                    smoothClimbRate[i] = Mathf.Lerp(smoothClimbRate[i], deltaY / dt, rateBlend);
                else
                    smoothClimbRate[i] = Mathf.Lerp(smoothClimbRate[i], 0f, rateBlend * .35f);

                float bank = Mathf.Clamp(-smoothYawRate[i] * .13f, -12f, 12f);
                float pitch = Mathf.Clamp(-smoothClimbRate[i] * 4.5f, -8f, 8f);
                model.SetPositionAndRotation(Vector3.Lerp(model.position, point, t),
                    Quaternion.Slerp(model.rotation, Quaternion.Euler(pitch, yaw, bank), sameId ? rotBlend : 1f));

                lods[i].Update(projection, model.position);
                if (shields[i] != null)
                {
                    if (mob.Shield > maxShields[i]) maxShields[i] = mob.Shield;
                    Vector3 hitDir = (playerPos - point);
                    Vector3 hitPoint = hitDir.sqrMagnitude > .01f ? point + hitDir.normalized * 1.4f : point + Vector3.forward;
                    float distance = Vector3.Distance(playerPos, point);
                    float opacity = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(fadeStart, fadeEnd, distance));
                    shields[i].Sync(mob.Shield, maxShields[i], hitPoint, opacity);
                }
            }
        }

        public void Dispose()
        {
            foreach (var effect in arrivals) effect?.Dispose();
            Object.Destroy(root.gameObject);
        }
    }
}
