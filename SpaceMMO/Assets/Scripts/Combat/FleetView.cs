using UnityEngine;

namespace SpaceMMO
{
    internal sealed class FleetView
    {
        private readonly HullDefinition[] hulls;
        private readonly Transform fallback;
        private readonly Transform[] models = new Transform[64];
        private readonly ShipLod[] lods = new ShipLod[64];
        private readonly uint[] ids = new uint[64];
        private readonly byte[] types = new byte[64];

        public FleetView(HullDefinition[] hulls, Transform fallback)
        {
            this.hulls = hulls;
            this.fallback = fallback;
        }

        public void Draw(PrototypeNetwork network, float blend, in ShipProjection projection)
        {
            for (int i = 0; i < network.PeerCount; i++)
            {
                var peer = network.Peers[i];
                var model = models[i];
                if (!model || types[i] != peer.Hull)
                {
                    if (model) Object.Destroy(model.gameObject);
                    var prefab = hulls[peer.Hull].hullModel;
                    model = models[i] = ContactPreview.CopyModel(prefab ? prefab.transform : fallback, null);
                    model.name = "Fleet " + hulls[peer.Hull].displayName;
                    types[i] = peer.Hull;
                    lods[i] = new ShipLod(model);
                    ShipShieldEffect.Attach(model, hostile: false, Mathf.Max(1, hulls[peer.Hull].shield));
                }
                float t = ids[i] == peer.Id ? blend : 1;
                ids[i] = peer.Id;
                if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
                model.SetPositionAndRotation(
                    Vector3.Lerp(model.position, new Vector3(peer.Position.x, 0, peer.Position.y), t),
                    Quaternion.Slerp(model.rotation, Quaternion.Euler(peer.Pitch, peer.Heading, peer.Bank), t));
                lods[i].Update(projection, model.position);
            }
            for (int i = network.PeerCount; i < models.Length && ids[i] != 0; i++)
            {
                ids[i] = 0;
                models[i].gameObject.SetActive(false);
            }
        }
    }
}
