using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Видимый 3D-щит корабля в стиле EVE Online с гексагональной сеткой и направленной волной попаданий.
    /// Работает через MaterialPropertyBlock без лишних аллокаций материалов.
    /// </summary>
    public sealed class ShipShieldEffect : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int HitColorId = Shader.PropertyToID("_HitColor");
        private static readonly int ShieldFractionId = Shader.PropertyToID("_ShieldFraction");
        private static readonly int BreakFlashId = Shader.PropertyToID("_BreakFlash");
        private static readonly int HitDir0Id = Shader.PropertyToID("_HitDir0");
        private static readonly int HitData0Id = Shader.PropertyToID("_HitData0");
        private static readonly int HitDir1Id = Shader.PropertyToID("_HitDir1");
        private static readonly int HitData1Id = Shader.PropertyToID("_HitData1");

        private static Mesh sharedSphereMesh;
        private static Material sharedMaterial;

        private MeshRenderer shieldRenderer;
        private MaterialPropertyBlock props;
        private Color baseColor = new Color(0.22f, 0.84f, 1.0f, 1.0f);
        private Color hitColor = new Color(0.80f, 0.97f, 1.0f, 1.0f);
        private Vector3 baseScale = Vector3.one;

        private int lastShield = -1;
        private bool wasUp;
        private bool cockpitHidden;
        private float breakTimer;
        private const float BreakDuration = 0.32f;
        private const float ImpactDuration = 0.42f;

        private Vector3 hitDir0 = Vector3.forward;
        private float hitAge0 = 1f;
        private float hitStrength0;
        private Vector3 hitDir1 = Vector3.back;
        private float hitAge1 = 1f;
        private float hitStrength1;
        private int nextSlot;

        public static ShipShieldEffect Attach(Transform shipRoot, bool hostile, int initialShield = 1)
        {
            if (shipRoot == null) return null;
            var existing = shipRoot.GetComponentInChildren<ShipShieldEffect>(true);
            if (existing != null) return existing;

            EnsureResources();
            if (sharedSphereMesh == null || sharedMaterial == null) return null;

            // Считаем локальные габариты только по корпусу (игнорируем длинные факелы двигателей и турели).
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            int bridgeLayer = LayerMask.NameToLayer("BridgeInterior");
            foreach (var r in shipRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.gameObject.layer == bridgeLayer) continue;
                if (IsIgnoredForShieldBounds(r.transform, shipRoot)) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }

            Vector3 localCenter = hasBounds ? shipRoot.InverseTransformPoint(bounds.center) : Vector3.zero;
            Vector3 invScale = shipRoot.lossyScale;
            Vector3 size = hasBounds ? bounds.size : new Vector3(2.4f, 1.4f, 4.4f);
            size = new Vector3(
                size.x / Mathf.Max(0.05f, Mathf.Abs(invScale.x)),
                size.y / Mathf.Max(0.05f, Mathf.Abs(invScale.y)),
                size.z / Mathf.Max(0.05f, Mathf.Abs(invScale.z)));
            // Компактный, пропорциональный эллипсоид щита вокруг корпуса (без избыточного растяжения).
            // Размер префаба до масштабирования у разных мобов произвольный.
            Vector3 shieldScale;
            if (hostile)
            {
                float minimum = Mathf.Max(size.x, size.y, size.z) * .55f;
                shieldScale = new Vector3(
                    Mathf.Max(size.x * 1.24f, minimum),
                    Mathf.Max(size.y * 1.38f, minimum),
                    Mathf.Max(size.z * 1.18f, minimum));
            }
            else
            {
                float maxCross = Mathf.Max(size.x, size.y, 1.2f);
                float clampedZ = Mathf.Min(size.z, maxCross * 2.35f);
                shieldScale = new Vector3(
                    Mathf.Max(size.x * 1.24f, 1.4f),
                    Mathf.Max(size.y * 1.38f, 1.15f),
                    Mathf.Max(clampedZ * 1.18f, 1.8f));
            }

            var go = new GameObject("Energy Shield");
            go.layer = shipRoot.gameObject.layer;
            go.transform.SetParent(shipRoot, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = shieldScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedSphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;

            var effect = go.AddComponent<ShipShieldEffect>();
            effect.shieldRenderer = mr;
            effect.baseScale = shieldScale;
            effect.props = new MaterialPropertyBlock();
            if (hostile)
            {
                effect.baseColor = new Color(1.0f, 0.45f, 0.16f, 1.0f);
                effect.hitColor = new Color(1.0f, 0.85f, 0.55f, 1.0f);
            }
            else
            {
                effect.baseColor = new Color(0.22f, 0.84f, 1.0f, 1.0f);
                effect.hitColor = new Color(0.78f, 0.97f, 1.0f, 1.0f);
            }
            effect.lastShield = initialShield;
            effect.wasUp = initialShield > 0;
            mr.enabled = initialShield > 0;
            return effect;
        }

        private static bool IsIgnoredForShieldBounds(Transform tr, Transform root)
        {
            while (tr != null && tr != root)
            {
                string n = tr.name;
                if (n.Contains("Thruster") || n.Contains("CoreFlame") || n.Contains("OuterPlume")
                    || n.Contains("GlowHalo") || n.Contains("TrailParticles") || n.Contains("Exhaust")
                    || n.Contains("Turret") || n.Contains("Weapon Mount") || n.Contains("Energy Shield"))
                    return true;
                tr = tr.parent;
            }
            return false;
        }

        private static void EnsureResources()
        {
            if (sharedSphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sharedSphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            if (sharedMaterial == null)
            {
                var shader = Shader.Find("SpaceMMO/EnergyShield");
                if (shader != null)
                {
                    sharedMaterial = new Material(shader) { name = "SpaceMMO_EnergyShield_Mat", hideFlags = HideFlags.HideAndDontSave };
                }
            }
        }

        public void TriggerImpact(Vector3 worldHitPoint, float strength = 1f)
        {
            Vector3 localDir = transform.InverseTransformPoint(worldHitPoint);
            if (localDir.sqrMagnitude < 0.0001f) localDir = Vector3.forward;
            localDir.Normalize();

            float str = Mathf.Clamp(strength, 0.55f, 1.6f);
            if (nextSlot == 0)
            {
                hitDir0 = localDir;
                hitAge0 = 0f;
                hitStrength0 = str;
            }
            else
            {
                hitDir1 = localDir;
                hitAge1 = 0f;
                hitStrength1 = str;
            }
            nextSlot = 1 - nextSlot;
        }

        public void SetCockpitHidden(bool hidden) => cockpitHidden = hidden;

        public void Sync(int shield, int maxShield, Vector3? incomingWorldPoint = null, float opacity = 1f)
        {
            if (shieldRenderer == null) return;
            if (lastShield >= 0 && shield < lastShield)
            {
                Vector3 hitPt = incomingWorldPoint ?? (transform.position + Random.onUnitSphere * 1.5f);
                float dmgRatio = Mathf.Clamp((lastShield - shield) / Mathf.Max(1f, maxShield * 0.15f), 0.7f, 1.5f);
                TriggerImpact(hitPt, dmgRatio);
            }
            lastShield = shield;

            bool up = shield > 0 && maxShield > 0;
            if (!up)
            {
                if (wasUp)
                {
                    wasUp = false;
                    breakTimer = BreakDuration;
                }
            }
            else
            {
                wasUp = true;
                breakTimer = 0f;
            }

            float dt = Time.deltaTime;
            if (hitAge0 < 1f) hitAge0 = Mathf.Min(1f, hitAge0 + dt / ImpactDuration);
            if (hitAge1 < 1f) hitAge1 = Mathf.Min(1f, hitAge1 + dt / ImpactDuration);
            if (breakTimer > 0f) breakTimer = Mathf.Max(0f, breakTimer - dt);

            bool show = opacity > 0f && !cockpitHidden && (up || breakTimer > 0f || hitAge0 < 1f || hitAge1 < 1f);
            if (shieldRenderer.enabled != show) shieldRenderer.enabled = show;
            if (!show) return;

            float breakFrac = breakTimer > 0f ? breakTimer / BreakDuration : 0f;
            transform.localScale = baseScale * (1f + (1f - (breakTimer > 0f ? breakFrac : 1f)) * 0.18f);

            props ??= new MaterialPropertyBlock();
            Color tint = baseColor;
            tint.a *= opacity;
            props.SetColor(ColorId, tint);
            props.SetColor(HitColorId, hitColor);
            props.SetFloat(ShieldFractionId, maxShield > 0 ? Mathf.Clamp01((float)shield / maxShield) : 0f);
            props.SetFloat(BreakFlashId, breakFrac);
            props.SetVector(HitDir0Id, new Vector4(hitDir0.x, hitDir0.y, hitDir0.z, 0f));
            props.SetVector(HitData0Id, new Vector4(hitAge0, hitStrength0, 0f, 0f));
            props.SetVector(HitDir1Id, new Vector4(hitDir1.x, hitDir1.y, hitDir1.z, 0f));
            props.SetVector(HitData1Id, new Vector4(hitAge1, hitStrength1, 0f, 0f));
            shieldRenderer.SetPropertyBlock(props);
        }
    }
}
