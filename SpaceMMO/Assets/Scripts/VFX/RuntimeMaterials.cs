using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    // Only materials constructed here are owned. Never destroy imported/shared assets.
    [DisallowMultipleComponent]
    internal sealed class RuntimeMaterials : MonoBehaviour
    {
        private readonly List<Material> owned = new(6);

        internal static Material Create(Transform owner, Shader shader)
        {
            if (!owner.TryGetComponent<RuntimeMaterials>(out var scope))
                scope = owner.gameObject.AddComponent<RuntimeMaterials>();
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            scope.owned.Add(material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (var material in owned)
                if (material) Destroy(material);
            owned.Clear();
        }
    }
}
