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
        private readonly TMPro.TMP_Text[] names = new TMPro.TMP_Text[64];
        private readonly ShipShieldEffect[] shields = new ShipShieldEffect[64];
        private int selected = -1;
        public uint SelectedId { get; set; }
        public Transform SelectedModel => selected >= 0 ? models[selected] : null;
        internal string NameAt(int i) => names[i].text;
        public string SelectedName => names[selected].text;
        public HullDefinition SelectedHull => hulls[types[selected]];

        public bool Pick(Camera view, Vector2 cursor)
        {
            if (!view) return false;
            float best = float.PositiveInfinity;
            int hit = -1;
            for (int i = 0; i < ids.Length && ids[i] != 0; i++)
            {
                var point = view.WorldToScreenPoint(models[i].position);
                if (point.z <= 0) continue;
                var edge = view.WorldToScreenPoint(models[i].position + view.transform.right * hulls[types[i]].visualRadius);
                float radius = Mathf.Max(12f, edge.x - point.x);
                float d = ((Vector2)point - cursor).sqrMagnitude;
                if (d > radius * radius || d >= best) continue;
                hit = i;
                best = d;
            }
            if (hit < 0) return false;
            SelectedId = ids[hit];
            return true;
        }

        public FleetView(HullDefinition[] hulls, Transform fallback)
        {
            this.hulls = hulls;
            this.fallback = fallback;
        }

        public void Draw(PrototypeNetwork network, float blend, in ShipProjection projection,
            Camera camera, CrewOverview overview, TMPro.TMP_FontAsset font, bool seated)
        {
            selected = -1;
            if (!seated) SelectedId = 0;
            var parent = (RectTransform)overview.transform;
            for (int i = 0; i < network.PeerCount; i++)
            {
                var peer = network.Peers[i];
                var model = models[i];
                if (!model || types[i] != peer.Hull)
                {
                    if (model) Object.Destroy(model.gameObject);
                    var prefab = hulls[peer.Hull].hullModel;
                    model = models[i] = ContactPreview.CopyModel(prefab ? prefab.transform : fallback, null);
                    // CopyModel excludes plumes. Measure the complete prefab just as the pilot does.
                    if (prefab) model.localScale *= SpaceScaleCatalog.ScaleForRadius(prefab.transform, hulls[peer.Hull].visualRadius);
                    model.name = "Fleet " + hulls[peer.Hull].displayName;
                    types[i] = peer.Hull;
                    lods[i] = new ShipLod(model);
                    shields[i] = ShipShieldEffect.Attach(model, hostile: false, 100);
                }
                if (!names[i])
                {
                    names[i] = EveUi.Text(parent, font, "", Vector2.zero, new Vector2(220,20), 13, EveUi.Accent);
                    names[i].raycastTarget = false;
                    names[i].richText = false;
                    names[i].transform.SetAsFirstSibling();
                }
                if (ids[i] != peer.Id)
                    names[i].text = peer.Nickname.Length > 0 ? peer.Nickname.ToString() : $"Pilot {peer.Id}";
                if (peer.Id == SelectedId) selected = i;
                if (shields[i]) shields[i].Sync(Mathf.RoundToInt(peer.Shield * 100), 100, null);
                float t = ids[i] == peer.Id ? blend : 1;
                ids[i] = peer.Id;
                if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
                model.SetPositionAndRotation(
                    Vector3.Lerp(model.position, new Vector3(peer.Position.x, peer.Altitude, peer.Position.y), t),
                    Quaternion.Slerp(model.rotation, Quaternion.Euler(peer.Pitch, peer.Heading, peer.Bank), t));
                lods[i].Update(projection, model.position);
                var screen = camera.WorldToScreenPoint(model.position + camera.transform.up * hulls[peer.Hull].visualRadius);
                names[i].enabled = seated && screen.z > 0 && camera.pixelRect.Contains(screen);
                if (names[i].enabled && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,null,out var local))
                    names[i].rectTransform.localPosition = local + Vector2.up * 11;
            }
            for (int i = network.PeerCount; i < models.Length && ids[i] != 0; i++)
            {
                ids[i] = 0;
                names[i].enabled = false;
                models[i].gameObject.SetActive(false);
            }
            if (selected < 0) SelectedId = 0;
            overview.ShowPeer(selected >= 0 ? network.Peers[selected] : default,
                selected >= 0 ? SelectedName : null, selected >= 0 ? SelectedHull.portrait : null);
        }
    }
}
