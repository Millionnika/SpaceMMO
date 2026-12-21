using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceMMO
{
    /// <summary>
    /// Физика космического тела (планета, астероид, станция и т.п.):
    /// столкновения с кораблём, гравитация, вращение и слой фона («грубина»).
    /// Создаётся в рантайме из SpaceObjectDefinition при построении сектора.
    /// </summary>
    public sealed class SpaceBody : MonoBehaviour
    {
        /// <summary>Слой «грубины»: виден в тактическом виде, но корабль проходит сквозь него.</summary>
        public const string BackdropLayer = "Backdrop";

        private SpaceObjectDefinition body;
        private Collider[] colliders = System.Array.Empty<Collider>();

        public Vector2 Center => new(transform.position.x, transform.position.z);
        public float Radius => body && body.radius > 0 ? body.radius : 0;
        public float Restitution => body ? body.collisionRestitution : 0f;
        public bool IsBackdrop => body && body.backdrop;
        private bool IsSpherical => body && (body.type is SpaceObjectType.Planet or SpaceObjectType.Star);

        /// <summary>Твердое тело: корабль не проходит сквозь него (в симуляции).</summary>
        public bool IsSolid => body && body.physics && body.radius > 0 && !body.backdrop;

        public void Bind(SpaceObjectDefinition definition)
        {
            body = definition;
            if (!body) return;
            transform.localRotation = Quaternion.AngleAxis(body.spinPhase, body.spinAxis.sqrMagnitude > 0 ? body.spinAxis : Vector3.up);
            int targetLayer = body.backdrop ? LayerMask.NameToLayer(BackdropLayer) : body.layer;
            if (targetLayer >= 0)
                SetLayerRecursively(gameObject, targetLayer);
            if (Application.isBatchMode) return;

            float parentScale = Mathf.Max(transform.lossyScale.x, 0.0001f);
            if (body.gravity && body.gravityRadius > 0)
                CreateSphere("Зона гравитации", body.gravityRadius, body.gravityColor, transform, parentScale, targetLayer, 2999, 1.4f, 0.45f, 0.28f);
            if (body.gravity && body.radius > 0)
            {
                var atmoColor = body.gravityColor;
                atmoColor.a = Mathf.Clamp(Mathf.Max(atmoColor.a * 2.8f, 0.42f), 0.32f, 0.72f);
                CreateSphere("Атмосфера", body.radius * 1.16f, atmoColor, transform, parentScale, targetLayer, 3000, 1.7f, 0.38f, 0.24f);
            }
            if (body.physics && !body.backdrop && body.radius > 0 && body.showCollisionSphere && body.collisionColor.a > 0.001f)
                CreateSphere("Зона столкновения", body.radius * 1.04f, body.collisionColor, transform, parentScale, targetLayer, 3001, 2.4f, 0.10f, 0.10f);
            RefreshColliders();
        }

        public void RefreshColliders() =>
            colliders = GetComponentsInChildren<Collider>(true);

        /// <summary>Проверяет столкновение корабля со сферой (для планет/звёзд) или реальным коллайдером модели.</summary>
        public bool TryResolveCollision(Vector2 shipPos, float shipAltitude, float shipRadius, out Vector2 resolvedPos, out Vector2 normal)
        {
            resolvedPos = shipPos;
            normal = Vector2.up;
            if (!IsSolid) return false;

            if (IsSpherical || colliders == null || colliders.Length == 0)
            {
                Vector2 offset = shipPos - Center;
                float distance = offset.magnitude;
                float limit = Radius + shipRadius;
                if (distance >= limit) return false;
                normal = distance < .0001f ? Vector2.up : offset / distance;
                resolvedPos = Center + normal * limit;
                return true;
            }

            Vector3 ship3D = new(shipPos.x, shipAltitude, shipPos.y);
            bool hit = false;
            float bestPush = 0f;
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (!col || !col.enabled) continue;
                Vector3 closest = col.ClosestPoint(ship3D);
                Vector2 deltaXZ = new(shipPos.x - closest.x, shipPos.y - closest.z);
                float dist3D = Vector3.Distance(ship3D, closest);
                if (dist3D >= shipRadius) continue;

                float distXZ = deltaXZ.magnitude;
                Vector2 dir = distXZ > .0001f ? deltaXZ / distXZ
                    : (shipPos - Center).sqrMagnitude > .0001f ? (shipPos - Center).normalized : Vector2.up;
                float penetration = shipRadius - dist3D;
                if (penetration > bestPush)
                {
                    bestPush = penetration;
                    normal = dir;
                    resolvedPos = new Vector2(closest.x, closest.z) + dir * shipRadius;
                    hit = true;
                }
            }
            return hit;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        /// <summary>Объёмный полупрозрачный шар (атмосфера, зона гравитации или столкновения) для изометрической камеры.</summary>
        private static void CreateSphere(string sphereName, float radius, Color color, Transform parent, float parentScale,
            int layer, int queue, float rimPower, float innerGlow, float edgeSoftness)
        {
            if (radius <= 0 || color.a <= 0.001f) return;
            var sphere = CreateOverlaySphere(sphereName, radius, parent, parentScale, layer);
            var renderer = sphere.GetComponent<MeshRenderer>();
            var shader = Shader.Find("SpaceMMO/Atmosphere");
            if (shader != null)
            {
                var material = new Material(shader);
                material.SetColor("_Color", color);
                material.SetFloat("_RimPower", rimPower);
                material.SetFloat("_InnerGlow", innerGlow);
                material.SetFloat("_EdgeSoftness", edgeSoftness);
                material.renderQueue = queue;
                renderer.material = material;
            }
            else
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                ConfigureUrpTransparent(material, color, queue);
                renderer.material = material;
            }
        }

        private static GameObject CreateOverlaySphere(string sphereName, float worldRadius, Transform parent, float parentScale, int layer)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = sphereName;
            if (layer >= 0) sphere.layer = layer;
            sphere.transform.SetParent(parent, false);
            sphere.transform.localScale = Vector3.one * (worldRadius * 2f / parentScale);
            Destroy(sphere.GetComponent<SphereCollider>());
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return sphere;
        }

        private static void ConfigureUrpTransparent(Material material, Color color, int queue)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = queue;
            material.SetColor("_BaseColor", color);
        }

        private void Update()
        {
            if (!body || body.spinSpeed <= 0) return;
            transform.Rotate(body.spinAxis.normalized, body.spinSpeed * Time.deltaTime, Space.World);
        }

        /// <summary>
        /// Гравитационное ускорение на корабль по закону Ньютона со сглаживанием у поверхности.
        /// Возвращает null, если тело не тянет или корабль вне зоны гравитации.
        /// </summary>
        public Vector2? GravityAt(Vector2 position)
        {
            if (!body || !body.gravity || body.gravityStrength <= 0 || body.gravityRadius <= 0) return null;
            Vector2 offset = Center - position;
            float distance = offset.magnitude;
            if (distance <= 0 || distance > body.gravityRadius) return null;
            float softening = Mathf.Max(body.gravitySoftening, .01f);
            float accel = body.gravityStrength * softening * softening / (distance * distance + softening * softening);
            accel = Mathf.Min(accel, body.gravityMaxAccel);
            return offset / distance * accel;
        }
    }
}
