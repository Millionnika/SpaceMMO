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

        public Vector2 Center => new(transform.position.x, transform.position.z);
        public float Radius => body && body.radius > 0 ? body.radius : 0;
        public float Restitution => body ? body.collisionRestitution : 0f;
        public bool IsBackdrop => body && body.backdrop;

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
                CreateSphere("Зона гравитации", body.gravityRadius, body.gravityColor, transform, parentScale, targetLayer, 2999, 1.8f, 0.22f, 0.28f);
            if (body.gravity && body.radius > 0)
            {
                var atmoColor = body.gravityColor;
                atmoColor.a = Mathf.Clamp(Mathf.Max(atmoColor.a * 3f, 0.58f), 0.4f, 0.85f);
                CreateSphere("Атмосфера", body.radius * 1.18f, atmoColor, transform, parentScale, targetLayer, 3000, 1.6f, 0.45f, 0.24f);
            }
            if (body.physics && !body.backdrop && body.radius > 0)
            {
                var colColor = body.collisionColor;
                if (colColor.a > 0.001f)
                {
                    colColor.a = Mathf.Max(colColor.a, 0.38f);
                    CreateSphere("Зона столкновения", body.radius * 1.04f, colColor, transform, parentScale, targetLayer, 3001, 2.4f, 0.10f, 0.10f);
                }
            }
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
