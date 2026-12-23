using UnityEngine;

namespace SpaceMMO
{
    // Background encounter, driven by the shared sector clock.
    internal sealed class SectorTraffic
    {
        private readonly Transform root, courier, pursuer, outgoing, incoming;
        private float clock;
        private readonly ShipLod courierLod, pursuerLod;

        public SectorTraffic(Transform ship, Transform drone, Transform shell, Material red)
        {
            root = new GameObject("Courier patrol").transform;
            courier = Clone(ship, .45f);
            pursuer = Clone(drone, .8f);
            courierLod = new ShipLod(courier);
            pursuerLod = new ShipLod(pursuer);
            outgoing = Object.Instantiate(shell, root);
            incoming = Object.Instantiate(shell, root);
            incoming.GetComponent<Renderer>().sharedMaterial = red;
        }

        private Transform Clone(Transform source, float scale)
        {
            var copy = new GameObject(source.name + " (traffic)").transform;
            copy.SetParent(root, false);
            foreach (var mesh in source.GetComponentsInChildren<MeshFilter>())
            {
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(copy, false);
                part.transform.localPosition = Quaternion.Inverse(source.rotation) * (mesh.transform.position - source.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * mesh.transform.rotation;
                part.transform.localScale = mesh.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = mesh.GetComponent<MeshRenderer>().sharedMaterials;
            }
            copy.localScale = Vector3.one * scale;
            return copy;
        }

        public void Draw(float time, in ShipProjection projection)
        {
            clock = Mathf.Abs(time - clock) > .3f ? time : Mathf.Lerp(clock + Time.deltaTime, time, .15f);
            float phase = clock * .12f;
            Fly(courier, phase, 0f);
            Fly(pursuer, phase - .55f, 4f);
            courierLod.Update(projection, courier.position);
            pursuerLod.Update(projection, pursuer.position);
            float cycle = Mathf.Repeat(clock, 4f);
            Shot(outgoing, courier.position, pursuer.position, cycle);
            Shot(incoming, pursuer.position, courier.position, cycle - 1.4f);
        }

        private static void Fly(Transform model, float angle, float offset)
        {
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            model.SetPositionAndRotation(new Vector3(-48 + 23 * x, 0, 27 + (14 + offset) * z),
                Quaternion.LookRotation(new Vector3(-23 * z, 0, (14 + offset) * x)));
        }

        private static void Shot(Transform shot, Vector3 start, Vector3 end, float age)
        {
            bool visible = age >= 0 && age < .7f;
            if (shot.gameObject.activeSelf != visible) shot.gameObject.SetActive(visible);
            if (visible) shot.SetPositionAndRotation(Vector3.Lerp(start, end, age / .7f), Quaternion.LookRotation(end - start));
        }

        public void Dispose()
        {
            if (root != null)
                Object.Destroy(root.gameObject);
        }
    }
}
