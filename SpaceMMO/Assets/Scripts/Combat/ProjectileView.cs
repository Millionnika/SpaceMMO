using UnityEngine;

namespace SpaceMMO
{
    internal sealed class ProjectileView
    {
        private const int MaxSalvo = 4;
        private readonly Transform shell;
        private readonly RailgunConfig[] railguns;
        private readonly Transform[] railShells;
        private readonly Transform[][] missileSalvos;
        private readonly Transform[] manualSalvo;
        private readonly float[] railAges;
        private readonly int[] lastShots;
        private readonly AudioClip fallbackShotClip, missileClip;
        private readonly CombatAudio audio;
        private readonly GameObject impactPrefab;
        private int displayedShot;
        private float shellAge;

        public ProjectileView(Transform parent, Transform shell, Material incomingMaterial, RailgunConfig[] railguns,
            int count, CombatAudio audio = null, AudioClip railClip = null, AudioClip missileClip = null, GameObject impactPrefab = null)
        {
            this.shell = shell;
            this.railguns = railguns;
            this.audio = audio;
            fallbackShotClip = railClip;
            this.missileClip = missileClip;
            this.impactPrefab = impactPrefab;

            int total = railguns.Length + count;
            railShells = new Transform[total];
            missileSalvos = new Transform[railguns.Length][];
            railAges = new float[total];
            lastShots = new int[total];
            for (int i = 0; i < total; i++)
            {
                railShells[i] = Object.Instantiate(shell, parent);
                if (i >= railguns.Length)
                    railShells[i].GetComponent<Renderer>().sharedMaterial = incomingMaterial;
            }

            Material missileMat = CreateMissileMaterial();
            for (int i = 0; i < railguns.Length; i++)
            {
                missileSalvos[i] = new Transform[MaxSalvo];
                for (int s = 0; s < MaxSalvo; s++)
                    missileSalvos[i][s] = CreateMissileVisual(parent, missileMat);
            }

            manualSalvo = new Transform[MaxSalvo];
            for (int s = 0; s < MaxSalvo; s++)
                manualSalvo[s] = CreateMissileVisual(parent, missileMat);
        }

        private static Material CreateMissileMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { color = new Color(1f, 0.56f, 0.14f, 1f), hideFlags = HideFlags.HideAndDontSave };
            return mat;
        }

        private static Transform CreateMissileVisual(Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Missile";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(0.11f, 0.24f, 0.11f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.38f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0.01f;
            trail.material = mat;
            trail.startColor = new Color(1f, 0.65f, 0.22f, 0.9f);
            trail.endColor = new Color(0.5f, 0.72f, 0.95f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        private static void PlaceArcMissile(Transform missile, Vector3 start3D, Vector3 end3D, float progress, float arcHeight, Vector3 lateralOffset)
        {
            Vector3 mid = (start3D + end3D) * 0.5f + Vector3.up * arcHeight + lateralOffset;
            float inv = 1f - progress;
            Vector3 pos = inv * inv * start3D + 2f * inv * progress * mid + progress * progress * end3D;
            Vector3 tangent = 2f * inv * (mid - start3D) + 2f * progress * (end3D - mid);
            Quaternion rot = tangent.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(tangent) * Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            missile.SetPositionAndRotation(pos, rot);
        }

        public void Draw(in FlightSnapshot state, Vector3 position)
        {
            bool manualMissile = railguns.Length > 0 && railguns[0] != null && railguns[0].kind == WeaponKind.Missile;
            UpdateShell(state, position.y, manualMissile);

            for (int i = 0; i < railShells.Length; i++)
            {
                var rail = state.Rails[i];
                bool newShot = lastShots[i] != rail.Sequence && rail.Sequence > 0;
                float age = lastShots[i] == rail.Sequence ? Mathf.Max(rail.Age, railAges[i] + Time.deltaTime) : rail.Age;
                lastShots[i] = rail.Sequence;
                railAges[i] = age;

                bool incoming = i >= railguns.Length;
                var gun = !incoming ? railguns[i] : null;
                float travel = incoming ? rail.Travel : gun != null ? gun.travel : 0f;
                bool visible = rail.Sequence > 0 && age < travel && travel > .001f;

                if (newShot && !incoming && audio != null)
                {
                    var clip = gun != null && gun.shotSound != null ? gun.shotSound
                        : (gun != null && gun.kind == WeaponKind.Missile ? missileClip : fallbackShotClip);
                    audio.Play(clip, gun != null && gun.kind == WeaponKind.Missile ? 0.36f : 0.28f);
                }

                bool isMissile = !incoming && gun != null && gun.kind == WeaponKind.Missile;
                var projectile = railShells[i];
                projectile.gameObject.SetActive(visible && !isMissile);

                if (!incoming && missileSalvos[i] != null)
                {
                    int salvoCount = isMissile && visible ? Mathf.Clamp(gun.salvoCount, 1, MaxSalvo) : 0;
                    for (int s = 0; s < MaxSalvo; s++)
                    {
                        var m = missileSalvos[i][s];
                        bool showM = s < salvoCount;
                        if (newShot && showM) m.GetComponent<TrailRenderer>()?.Clear();
                        if (m.gameObject.activeSelf != showM) m.gameObject.SetActive(showM);
                    }
                    if (isMissile && visible)
                    {
                        int row = state.Contacts.Row(rail.Target);
                        float startY = position.y + .25f;
                        bool liveMob = row > 0 && state.Contacts.Mobs[row - 1].Id != 0;
                        float endY = liveMob ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                        Vector2 end2D = liveMob ? state.Contacts.Mobs[row - 1].Position : rail.End;
                        Vector3 start3D = new(rail.Origin.x, startY, rail.Origin.y);
                        Vector3 end3D = new(end2D.x, endY, end2D.y);
                        Vector3 right = Vector3.Cross(Vector3.up, (end3D - start3D).normalized);
                        float progress = Mathf.Clamp01(age / travel);
                        float arcH = Mathf.Max(1.1f, gun.arcHeight);
                        float spread = Mathf.Max(0.4f, gun.lateralSpread);
                        for (int s = 0; s < salvoCount; s++)
                        {
                            float side = salvoCount == 1 ? 0f : (s - (salvoCount - 1) * 0.5f);
                            Vector3 lat = right * (side * spread) + Vector3.up * (Mathf.Abs(side) * 0.45f);
                            PlaceArcMissile(missileSalvos[i][s], start3D, end3D, progress, arcH, lat);
                        }
                    }
                    continue;
                }

                if (!visible) continue;
                float prog = Mathf.Clamp01(age / travel);
                float sy, ey;
                if (incoming)
                {
                    int mobIndex = i - railguns.Length;
                    float mobY = mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length
                        ? state.Contacts.Mobs[mobIndex].Altitude : 0f;
                    if (rail.Target != 0) rail.End = new Vector2(position.x, position.z);
                    sy = mobY + .15f;
                    ey = rail.Target != 0 ? position.y + .2f : position.y;
                }
                else
                {
                    int row = state.Contacts.Row(rail.Target);
                    sy = position.y + .2f;
                    ey = row > 0 ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                }

                Vector3 s3D = new(rail.Origin.x, sy, rail.Origin.y);
                Vector3 e3D = new(rail.End.x, ey, rail.End.y);
                Vector3 delta = e3D - s3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                projectile.SetPositionAndRotation(Vector3.Lerp(s3D, e3D, prog), rot);
            }
        }

        private void UpdateShell(in FlightSnapshot state, float shipY, bool asMissileSalvo)
        {
            bool newShot = displayedShot != state.ShotId && state.ShotId != 0;
            if (displayedShot != state.ShotId)
            {
                displayedShot = state.ShotId;
                shellAge = state.ShotAge;
            }
            else
                shellAge = Mathf.Max(state.ShotAge, shellAge + Time.deltaTime);

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime && state.ShotFlightTime > .001f;
            if (newShot && audio != null)
                audio.Play(asMissileSalvo ? missileClip : fallbackShotClip, asMissileSalvo ? 0.45f : 0.35f);

            shell.gameObject.SetActive(visible && !asMissileSalvo);
            int salvoCount = visible && asMissileSalvo ? 3 : 0;
            for (int s = 0; s < MaxSalvo; s++)
            {
                var m = manualSalvo[s];
                bool showM = s < salvoCount;
                if (newShot && showM) m.GetComponent<TrailRenderer>()?.Clear();
                if (m.gameObject.activeSelf != showM) m.gameObject.SetActive(showM);
            }
            if (!visible) return;

            float progress = Mathf.Clamp01(shellAge / state.ShotFlightTime);
            Vector3 start3D = new(state.ShotOrigin.x, shipY + .6f, state.ShotOrigin.y);
            Vector3 end3D = new(state.ShotEnd.x, state.ShotEndY, state.ShotEnd.y);
            if (asMissileSalvo)
            {
                Vector3 right = Vector3.Cross(Vector3.up, (end3D - start3D).normalized);
                for (int s = 0; s < salvoCount; s++)
                {
                    float side = s - 1f;
                    PlaceArcMissile(manualSalvo[s], start3D, end3D, progress, 2.2f, right * (side * 0.8f));
                }
            }
            else
            {
                Vector3 delta = end3D - start3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                shell.SetPositionAndRotation(Vector3.Lerp(start3D, end3D, progress), rot);
            }
        }
    }
}
