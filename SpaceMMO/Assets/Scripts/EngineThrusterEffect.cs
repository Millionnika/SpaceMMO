using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Модульный эффект сопла двигателя корабля/дрона.
    /// Все параметры и дочерние детали можно редактировать прямо на префабе в Инспекторе.
    /// </summary>
    public sealed class EngineThrusterEffect : MonoBehaviour
    {
        [Header("Детали сопла")]
        public Transform coreFlame;
        public Transform outerPlume;
        public Transform glowHalo;
        public ParticleSystem trailParticles;

        [Header("Параметры тяги")]
        [Range(0f, 1f)] public float idleScale = .22f;
        [Min(.1f)] public float maxLength = 2.4f;
        [Min(.05f)] public float maxRadius = .85f;
        [Min(0f)] public float responseSpeed = 10f;

        [Header("Мерцание и частицы")]
        [Min(0f)] public float flickerSpeed = 28f;
        [Range(0f, .5f)] public float flickerAmount = .14f;
        [Min(0f)] public float maxParticleRate = 45f;

        [Header("Цвета плазмы")]
        public Color coreColor = new Color(.55f, .92f, 1f, 1f);
        public Color outerColor = new Color(.14f, .48f, 1f, .75f);

        private float currentThrust;
        private MaterialPropertyBlock mpb;
        private Renderer[] flameRenderers;
        private float phaseOffset;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int OuterColorId = Shader.PropertyToID("_OuterColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            flameRenderers = GetComponentsInChildren<Renderer>(true);
            phaseOffset = transform.position.x * 1.7f + transform.position.z * 2.3f;
        }

        public void SetThrust(float target01)
        {
            target01 = Mathf.Clamp01(target01);
            currentThrust = Mathf.Lerp(currentThrust, target01, 1f - Mathf.Exp(-responseSpeed * Time.deltaTime));
            float level = Mathf.Lerp(idleScale, 1f, currentThrust);
            float flicker = 1f + Mathf.Sin(Time.time * flickerSpeed + phaseOffset) * flickerAmount;

            if (coreFlame)
                coreFlame.localScale = new Vector3(maxRadius * .48f * level, maxRadius * .48f * level, maxLength * .65f * level * flicker);
            if (outerPlume)
                outerPlume.localScale = new Vector3(maxRadius * level, maxRadius * level, maxLength * level * flicker);
            if (glowHalo)
                glowHalo.localScale = Vector3.one * (maxRadius * 1.45f * (0.6f + 0.6f * currentThrust) * flicker);

            if (mpb != null && flameRenderers != null)
            {
                Color c = coreColor;
                c.a *= Mathf.Lerp(.45f, 1f, currentThrust);
                Color o = outerColor;
                o.a *= Mathf.Lerp(.35f, 1f, currentThrust);
                mpb.SetColor(ColorId, c);
                mpb.SetColor(OuterColorId, o);
                mpb.SetFloat(IntensityId, Mathf.Lerp(1.1f, 2.5f, currentThrust));
                for (int i = 0; i < flameRenderers.Length; i++)
                {
                    var r = flameRenderers[i];
                    if (r && !(r is ParticleSystemRenderer))
                        r.SetPropertyBlock(mpb);
                }
            }

            if (trailParticles)
            {
                var emission = trailParticles.emission;
                emission.rateOverTime = maxParticleRate * currentThrust;
            }
        }
    }
}
