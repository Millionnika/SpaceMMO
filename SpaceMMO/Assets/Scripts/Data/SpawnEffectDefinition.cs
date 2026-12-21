using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Эффект появления")]
    public sealed class SpawnEffectDefinition : ScriptableObject
    {
        public GameObject prefab;
        public AudioClip sound;
    }
}
