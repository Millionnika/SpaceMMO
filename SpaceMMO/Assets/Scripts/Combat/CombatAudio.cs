using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Пул звуковых эффектов боя и интерфейса (адаптировано из Rogulike AI 1).
    /// </summary>
    internal sealed class CombatAudio
    {
        private readonly AudioSource[] sources;
        private int cursor;

        public CombatAudio(Transform parent, int voices = 6)
        {
            var root = new GameObject("Combat Audio").transform;
            root.SetParent(parent, false);
            sources = new AudioSource[Mathf.Max(2, voices)];
            for (int i = 0; i < sources.Length; i++)
            {
                var src = new GameObject("Voice " + i, typeof(AudioSource)).GetComponent<AudioSource>();
                src.transform.SetParent(root, false);
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                sources[i] = src;
            }
        }

        public void Play(AudioClip clip, float volume = .45f, float pitchSpread = .07f)
        {
            if (clip == null || sources.Length == 0) return;
            var src = sources[cursor];
            cursor = (cursor + 1) % sources.Length;
            src.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            src.volume = Mathf.Clamp01(volume);
            src.PlayOneShot(clip);
        }
    }
}
