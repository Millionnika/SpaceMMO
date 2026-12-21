using UnityEngine;

namespace SpaceMMO
{
    // One reusable effect per slot. Created lazily when the countdown first becomes visible.
    public sealed class ArrivalView
    {
        private readonly SpawnGroup group;
        private readonly Transform parent;
        private GameObject instance;
        private LineRenderer[] rings;
        private Material material;
        private AudioSource sound;

        public ArrivalView(SpawnGroup group, Transform parent)
        {
            this.group = group;
            this.parent = parent;
        }

        public void Draw(Vector2 point, float left)
        {
            if (left <= 0)
            {
                if (instance && instance.activeSelf) instance.SetActive(false);
                return;
            }
            if (!instance) Build();
            instance.transform.position = new Vector3(point.x, 0, point.y);
            if (!instance.activeSelf)
            {
                instance.SetActive(true);
                if (sound) sound.Play();
            }
            if (rings == null) return;
            float progress = Mathf.Clamp01(1 - left / group.duration);
            for (int i = 0; i < rings.Length; i++)
            {
                float phase = Mathf.Repeat(progress * 2 + i / 3f, 1);
                var ring = rings[i];
                float size = group.effect == Arrival.Flash ? .1f + 3 * progress :
                    group.effect == Arrival.Warp ? 2 * (1 - phase) : 1 + phase;
                ring.transform.localScale = Vector3.one * size;
                ring.widthMultiplier = group.effect == Arrival.Flash ? 1 - progress : .06f + .2f * (1 - phase);
                ring.transform.localPosition = group.effect == Arrival.Warp ? Vector3.back * (1 - progress) * (i+1) * 2 : Vector3.zero;
            }
        }

        private void Build()
        {
            instance = new GameObject("Arrival");
            instance.transform.SetParent(parent, false);
            instance.SetActive(false);
            if (group.effect == Arrival.Custom)
            {
                Object.Instantiate(group.visual.prefab, instance.transform, false);
                if (Application.isPlaying && group.visual.sound)
                {
                    sound = instance.AddComponent<AudioSource>();
                    sound.clip = group.visual.sound;
                    sound.playOnAwake = false;
                    sound.spatialBlend = 1;
                }
                return;
            }
            material = new Material(Shader.Find("Sprites/Default"));
            rings = new LineRenderer[3];
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i] = new GameObject("Wave").AddComponent<LineRenderer>();
                ring.transform.SetParent(instance.transform, false);
                ring.transform.localRotation = Quaternion.Euler(i == 0 ? 90 : i * 22, 0, 0);
                ring.sharedMaterial = material;
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.startColor = group.effect == Arrival.Flash ? Color.white : Color.cyan;
                ring.endColor = new Color(.08f,.32f,1);
                ring.positionCount = 48;
                for (int k = 0; k < ring.positionCount; k++)
                {
                    float angle = k * 2 * Mathf.PI / ring.positionCount;
                    ring.SetPosition(k, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0));
                }
            }
        }

        public void Dispose()
        {
            if (!material) return;
            if (Application.isPlaying) Object.Destroy(material);
            else Object.DestroyImmediate(material);
        }
    }
}
