using UnityEngine;
using static UnityEngine.Object;

namespace SpaceMMO
{
    internal static class SectorScene
    {
        internal static void Apply(SectorDefinition sector, Transform ship, Transform berth,
            Camera flightCamera, Camera windowCamera, Light sectorSun, CrewOverview overview,
            Vector2? arrivalPosition, float arrivalHeading)
        {
            var entry = sector.Entry(0, out var start);
            start = arrivalPosition ?? start;
            var position = new Vector3(start.x,0,start.y);
            flightCamera.transform.position += position - ship.position;
            ship.SetPositionAndRotation(position,Quaternion.Euler(0,arrivalPosition.HasValue ? arrivalHeading : entry.heading,0));
            if (sectorSun)
            {
                sectorSun.color = sector.sunlight;
                sectorSun.intensity = sector.intensity;
                Vector2 starPos = default;
                bool hasStar = false;
                foreach (var p in sector.points)
                    if (p.definition && p.definition.type == SpaceObjectType.Star)
                    {
                        starPos = p.position;
                        hasStar = true;
                        break;
                    }
                if (hasStar && starPos.sqrMagnitude > 1f)
                {
                    Vector3 lightDir = new Vector3(-starPos.x, 0f, -starPos.y).normalized;
                    float yaw = Mathf.Atan2(lightDir.x, lightDir.z) * Mathf.Rad2Deg;
                    sectorSun.transform.rotation = Quaternion.Euler(14f, yaw, 0f);
                }
                else
                    sectorSun.transform.rotation = Quaternion.Euler(sector.sunAngles.x, sector.sunAngles.y, 0f);

                EnsureRimLight(sectorSun.transform.eulerAngles.y);
            }
            RenderSettings.skybox = sector.skybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.22f, .44f, .64f, 1f);
            RenderSettings.ambientEquatorColor = new Color(.18f, .24f, .38f, 1f);
            RenderSettings.ambientGroundColor = new Color(.28f, .15f, .24f, 1f);
            foreach (var cam in new[] { flightCamera,windowCamera })
            {
                if (!cam) continue;
                cam.backgroundColor = sector.background;
                cam.clearFlags = sector.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            }
            bool used = false;
            foreach (var point in sector.points)
            {
                if (point.kind is SectorKind.Entry or SectorKind.Sanctuary) continue;
                var prefab = point.definition ? point.definition.prefab : point.model;
                if (!prefab && !point.IsDock) continue;
                Transform station;
                if (prefab) station = Instantiate(prefab).transform;
                else if (used) station = Instantiate(berth);
                else { station = berth; used = true; }
                float yElevation = point.overrideElevation ? point.elevation : (point.definition ? point.definition.elevation : 0f);
                station.position = new Vector3(point.position.x, prefab ? yElevation : berth.position.y + yElevation, point.position.y);
                station.name = point.Title;
                ApplyBodyPhysics(station, point);
                overview.RegisterModel(point, station);
            }
            berth.gameObject.SetActive(used);

        }

        private static void EnsureRimLight(float sunYaw)
        {
            var go = new GameObject("EVE Rim Light");
            var rimLight = go.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.shadows = LightShadows.None;
            rimLight.intensity = .52f;
            rimLight.transform.rotation = Quaternion.Euler(16f, sunYaw + 155f, 0f);
        }

        internal static SpaceBody[] CreateSimulationBodies(SectorDefinition sector, Transform parent)
        {
            var spawned = new System.Collections.Generic.List<SpaceBody>();
            foreach (var point in sector.points)
            {
                if (point.kind is SectorKind.Entry or SectorKind.Sanctuary || !point.definition) continue;
                var body = point.definition;
                if (body.backdrop || (!body.physics && !body.gravity)) continue;
                var holder = new GameObject(point.Title);
                holder.transform.position = new Vector3(point.position.x, 0f, point.position.y);
                var spaceBody = holder.AddComponent<SpaceBody>();
                holder.transform.SetParent(parent, true);
                spaceBody.Bind(body,true);
                spawned.Add(spaceBody);
            }
            return spawned.ToArray();
        }

        private static void ApplyBodyPhysics(Transform station, SectorPoint point)
        {
            var body = point.definition;
            if (!body) return;
            bool backdrop = body.backdrop;
            if (!body.physics && !body.gravity && !backdrop) return;
            if (body.radius > 0)
            {
                float modelRadius = MeasureModelRadius(station);
                station.localScale *= body.radius / modelRadius;
            }
            var spaceBody = station.GetComponent<SpaceBody>();
            if (!spaceBody) spaceBody = station.gameObject.AddComponent<SpaceBody>();
            spaceBody.Bind(body);
            if (body.physics && body.radius > 0 && !backdrop)
            {
                var existing = station.GetComponentsInChildren<Collider>(true);
                if (existing.Length == 0)
                {
                    if (body.type is SpaceObjectType.Planet or SpaceObjectType.Star)
                        existing = new Collider[] { station.gameObject.AddComponent<SphereCollider>() };
                    else
                    {
                        var meshes = station.GetComponentsInChildren<MeshFilter>(true);
                        var created = new System.Collections.Generic.List<Collider>(meshes.Length);
                        foreach (var mf in meshes)
                        {
                            if (!mf.sharedMesh) continue;
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            mc.convex = true;
                            created.Add(mc);
                        }
                        if (created.Count == 0)
                            created.Add(station.gameObject.AddComponent<BoxCollider>());
                        existing = created.ToArray();
                    }
                }
                foreach (var col in existing)
                    col.isTrigger = body.isTrigger;
                spaceBody.RefreshColliders();
            }

        }

        private static float MeasureModelRadius(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return .5f;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float maxExtent = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
            return maxExtent > .001f ? maxExtent : .5f;
        }
    }
}
