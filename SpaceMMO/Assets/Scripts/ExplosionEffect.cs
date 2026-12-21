using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Эффект взрыва корабля/дрона: вспышка ядра, ударная волна и разлёт частиц.
    /// </summary>
    public sealed class ExplosionEffect : MonoBehaviour
    {
        public Transform coreFlash;
        public Transform shockwaveRing;
        public ParticleSystem sparks;
        [Min(.2f)] public float duration = 1.1f;
        [Min(.5f)] public float maxRadius = 4.6f;

        private float age;
        private MaterialPropertyBlock mpb;
        private Renderer coreRenderer, ringRenderer;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public static void Spawn(GameObject prefab, Vector3 position, float scale = 1f)
        {
            if (!prefab) return;
            var go = Instantiate(prefab, position, Quaternion.identity);
            go.transform.localScale = Vector3.one * scale;
            if (go.TryGetComponent<ExplosionEffect>(out var fx))
                fx.Begin();
            else
                Destroy(go, 1.5f);
        }

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (coreFlash) coreRenderer = coreFlash.GetComponent<Renderer>();
            if (shockwaveRing) ringRenderer = shockwaveRing.GetComponent<Renderer>();
        }

        public void Begin()
        {
            age = 0f;
            if (sparks) sparks.Play(true);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            float flashT = Mathf.Clamp01(age / (duration * .35f));
            float coreScale = Mathf.Lerp(.35f, maxRadius * .72f, 1f - Mathf.Pow(1f - flashT, 2f));
            if (coreFlash)
                coreFlash.localScale = Vector3.one * coreScale;
            if (coreRenderer)
            {
                Color c = Color.Lerp(new Color(1f, .92f, .62f, 1f), new Color(1f, .38f, .1f, 0f), t);
                mpb.SetColor(ColorId, c);
                coreRenderer.SetPropertyBlock(mpb);
            }

            float ringScale = Mathf.Lerp(.4f, maxRadius * 1.45f, 1f - Mathf.Pow(1f - t, 3f));
            if (shockwaveRing)
                shockwaveRing.localScale = new Vector3(ringScale, ringScale * .15f, ringScale);
            if (ringRenderer)
            {
                Color rc = new Color(1f, .68f, .28f, (1f - t) * .75f);
                mpb.SetColor(ColorId, rc);
                ringRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
