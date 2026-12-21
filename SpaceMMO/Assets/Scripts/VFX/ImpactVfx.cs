using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Пулированный лёгкий VFX попадания снарядов и ракет (вспышка + ударная волна, адаптировано из Rogulike AI 1).
    /// Без аллокаций GameObject/Material в разгар боя.
    /// </summary>
    internal sealed class ImpactVfx
    {
        private struct Entry
        {
            public Transform Root;
            public Renderer FlashRenderer;
            public Renderer RingRenderer;
            public MaterialPropertyBlock FlashProps;
            public MaterialPropertyBlock RingProps;
            public Color BaseColor;
            public float Age;
            public float Duration;
            public float MaxScale;
            public bool Active;
        }

        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        private readonly Entry[] pool;
        private int cursor;

        public ImpactVfx(Transform parent, int capacity = 20)
        {
            var root = new GameObject("Impact VFX Pool").transform;
            root.SetParent(parent, false);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(unlit) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor(ColorId, Color.white);
            mat.SetColor(LegacyColorId, Color.white);

            var quadMesh = CreateRingQuadMesh();
            var sphereTmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphereMesh = sphereTmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sphereTmp);

            pool = new Entry[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var go = new GameObject("Impact " + i);
                go.transform.SetParent(root, false);
                go.SetActive(false);

                var flashGo = new GameObject("Flash", typeof(MeshFilter), typeof(MeshRenderer));
                flashGo.transform.SetParent(go.transform, false);
                flashGo.GetComponent<MeshFilter>().sharedMesh = sphereMesh;
                var fMr = flashGo.GetComponent<MeshRenderer>();
                fMr.sharedMaterial = mat;
                fMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fMr.receiveShadows = false;

                var ringGo = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
                ringGo.transform.SetParent(go.transform, false);
                ringGo.transform.localScale = new Vector3(1.6f, 1.6f, 1.6f);
                ringGo.GetComponent<MeshFilter>().sharedMesh = quadMesh;
                var rMr = ringGo.GetComponent<MeshRenderer>();
                rMr.sharedMaterial = mat;
                rMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rMr.receiveShadows = false;

                pool[i] = new Entry
                {
                    Root = go.transform,
                    FlashRenderer = fMr,
                    RingRenderer = rMr,
                    FlashProps = new MaterialPropertyBlock(),
                    RingProps = new MaterialPropertyBlock()
                };
            }
        }

        private static Mesh CreateRingQuadMesh()
        {
            var mesh = new Mesh { name = "ImpactRingHex" };
            const int seg = 16;
            var verts = new Vector3[seg * 2];
            var tris = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * (Mathf.PI * 2f / seg);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * 0.72f, 0f, s * 0.72f);
                verts[i * 2 + 1] = new Vector3(c * 1.0f, 0f, s * 1.0f);
                int n = (i + 1) % seg;
                int t = i * 6;
                tris[t] = i * 2; tris[t + 1] = i * 2 + 1; tris[t + 2] = n * 2 + 1;
                tris[t + 3] = i * 2; tris[t + 4] = n * 2 + 1; tris[t + 5] = n * 2;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Spawn(Vector3 position, float radius, Color color)
        {
            ref var e = ref pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            e.Root.position = position;
            e.Root.rotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f));
            e.Root.gameObject.SetActive(true);
            e.BaseColor = color;
            e.Age = 0f;
            e.Duration = radius > 1.5f ? 0.34f : 0.22f;
            e.MaxScale = Mathf.Max(0.75f, radius);
            e.Active = true;
        }

        public void Update(float dt)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                ref var e = ref pool[i];
                if (!e.Active) continue;
                e.Age += dt;
                float p = e.Age / e.Duration;
                if (p >= 1f)
                {
                    e.Active = false;
                    e.Root.gameObject.SetActive(false);
                    continue;
                }
                float fade = 1f - p;
                float flashScale = Mathf.Lerp(e.MaxScale * 0.45f, e.MaxScale * 0.08f, p);
                e.FlashRenderer.transform.localScale = Vector3.one * flashScale;
                Color fc = Color.Lerp(Color.white, e.BaseColor, p);
                fc.a = fade;
                e.FlashProps.SetColor(ColorId, fc);
                e.FlashProps.SetColor(LegacyColorId, fc);
                e.FlashRenderer.SetPropertyBlock(e.FlashProps);

                float ringScale = Mathf.Lerp(e.MaxScale * 0.35f, e.MaxScale * 1.45f, 1f - fade * fade);
                e.RingRenderer.transform.localScale = Vector3.one * ringScale;
                Color rc = e.BaseColor;
                rc.a = fade * 0.85f;
                e.RingProps.SetColor(ColorId, rc);
                e.RingProps.SetColor(LegacyColorId, rc);
                e.RingRenderer.SetPropertyBlock(e.RingProps);
            }
        }
    }
}
