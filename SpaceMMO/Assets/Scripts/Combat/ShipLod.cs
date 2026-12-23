using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    // One projection per view, shared by every ship. Orthographic zoom has no depth falloff.
    internal readonly struct ShipProjection
    {
        private readonly Vector3 eye;
        private readonly float scale;
        private readonly bool perspective;

        public ShipProjection(Camera camera, float fullDetailPixels)
        {
            eye = camera.transform.position;
            perspective = !camera.orthographic;
            float halfHeight = perspective ? Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) : camera.orthographicSize;
            scale = camera.pixelHeight / (2f * halfHeight * Mathf.Max(1f, fullDetailPixels));
        }

        public float Coverage(Vector3 position, float diameter) =>
            diameter * scale / (perspective ? Mathf.Max(.01f, Vector3.Distance(eye, position)) : 1f);
    }

    internal sealed class ShipLod
    {
        private readonly List<(MeshRenderer renderer, int last)> parts = new();
        private readonly float diameter;
        private int level = -1;
        private int maximum;

        public ShipLod(Transform model)
        {
            Bounds bounds = default;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                int last = filter.sharedMesh.lodCount - 1;
                if (last < 1) continue;
                if (parts.Count == 0) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                parts.Add((renderer, last));
                maximum = Mathf.Max(maximum, last);
            }
            diameter = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        }

        public void Update(in ShipProjection projection, Vector3 position)
        {
            if (maximum == 0) return;
            float coverage = projection.Coverage(position, diameter);
            int next = Mathf.Max(0, level);
            // Separate thresholds prevent flicker around a boundary.
            while (next < maximum && coverage * (1 << next) < .9f) next++;
            while (next > 0 && coverage * (1 << (next - 1)) > 1.1f) next--;
            if (next == level) return;
            level = next;
            foreach (var part in parts)
                part.renderer.forceMeshLod = (short)Mathf.Min(level, part.last);
        }
    }
}
