using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Отрисовка трассеров рельсотронов и оптимизированных ракетных залпов EVE без TrailRenderer-лагов.
    /// </summary>
    internal sealed class ProjectileView
    {
        private const int MaxSalvo = 4;
        private const int SmokePoolSize = 36;

        private struct SmokePuff
        {
            public Transform Transform;
            public Renderer Renderer;
            public MaterialPropertyBlock Props;
            public float Age;
            public float Life;
            public float StartScale;
            public bool Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        private readonly Transform shell;
        private readonly RailgunConfig[] railguns;
        private readonly Transform[] railShells;
        private readonly Vector3[] lastRailEnd;
        private readonly Vector3[] cachedStart3D;
        private readonly bool[] wasVisible;
        private readonly Transform[][] missileSalvos;
        private readonly Transform[] manualSalvo;
        private readonly float[] railAges;
        private readonly int[] lastShots;
        private readonly AudioClip fallbackShotClip, missileClip;
        private readonly CombatAudio audio;
        private readonly ImpactVfx impacts;
        private readonly SmokePuff[] smokePool;
        private int smokeCursor;
        private float smokeTimer;
        private int displayedShot;
        private float shellAge;
        private bool wasManualVisible;
        private Vector3 lastManualEnd;
        private Vector3 cachedManualStart3D;

        public ProjectileView(Transform parent, Transform shell, Material incomingMaterial, RailgunConfig[] railguns,
            int count, CombatAudio audio = null, AudioClip railClip = null, AudioClip missileClip = null, GameObject impactPrefab = null)
        {
            this.shell = shell;
            this.railguns = railguns;
            this.audio = audio;
            fallbackShotClip = railClip;
            this.missileClip = missileClip;
            impacts = new ImpactVfx(parent, 20);

            // Яркий EVE-материал для рельсотронных снарядов (чтобы «Искра» была хорошо заметна).
            var playerBoltMat = CreateUnlitMaterial(new Color(0.45f, 0.96f, 1.0f, 1.0f));
            var enemyBoltMat = CreateUnlitMaterial(new Color(1.0f, 0.42f, 0.18f, 1.0f));
            ConfigureBolt(shell, playerBoltMat);

            int total = railguns.Length + count;
            railShells = new Transform[total];
            lastRailEnd = new Vector3[total];
            cachedStart3D = new Vector3[total];
            wasVisible = new bool[total];
            missileSalvos = new Transform[railguns.Length][];
            railAges = new float[total];
            lastShots = new int[total];
            for (int i = 0; i < total; i++)
            {
                railShells[i] = Object.Instantiate(shell, parent);
                ConfigureBolt(railShells[i], i >= railguns.Length ? enemyBoltMat : playerBoltMat);
            }

            Material missileBodyMat = CreateUnlitMaterial(new Color(0.88f, 0.92f, 0.98f, 1f));
            Material missileFlareMat = CreateUnlitMaterial(new Color(1.0f, 0.62f, 0.18f, 1f));
            for (int i = 0; i < railguns.Length; i++)
            {
                missileSalvos[i] = new Transform[MaxSalvo];
                for (int s = 0; s < MaxSalvo; s++)
                    missileSalvos[i][s] = CreateMissileVisual(parent, missileBodyMat, missileFlareMat);
            }

            manualSalvo = new Transform[MaxSalvo];
            for (int s = 0; s < MaxSalvo; s++)
                manualSalvo[s] = CreateMissileVisual(parent, missileBodyMat, missileFlareMat);

            smokePool = CreateSmokePool(parent);
        }

        private static Material CreateUnlitMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor(BaseColorId, color);
            mat.SetColor(LegacyColorId, color);
            return mat;
        }

        private static void ConfigureBolt(Transform bolt, Material mat)
        {
            bolt.localScale = new Vector3(0.22f, 0.22f, 2.25f);
            foreach (var r in bolt.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static Transform CreateMissileVisual(Transform parent, Material bodyMat, Material flareMat)
        {
            var root = new GameObject("Missile").transform;
            root.SetParent(parent, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.13f, 0.34f, 0.13f);
            var bmr = body.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = bodyMat;
            bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bmr.receiveShadows = false;

            var flare = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(flare.GetComponent<Collider>());
            flare.transform.SetParent(root, false);
            flare.transform.localPosition = new Vector3(0f, 0f, -0.36f);
            flare.transform.localScale = new Vector3(0.19f, 0.19f, 0.42f);
            var fmr = flare.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = flareMat;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fmr.receiveShadows = false;

            root.gameObject.SetActive(false);
            return root;
        }

        private static SmokePuff[] CreateSmokePool(Transform parent)
        {
            var pool = new SmokePuff[SmokePoolSize];
            var holder = new GameObject("Missile Smoke Pool").transform;
            holder.SetParent(parent, false);
            var mat = CreateUnlitMaterial(new Color(0.76f, 0.86f, 0.96f, 0.65f));
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);

            for (int i = 0; i < SmokePoolSize; i++)
            {
                var go = new GameObject("Smoke", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(holder, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                pool[i] = new SmokePuff
                {
                    Transform = go.transform,
                    Renderer = mr,
                    Props = new MaterialPropertyBlock()
                };
            }
            return pool;
        }

        private void EmitSmoke(Vector3 pos, float scale)
        {
            ref var s = ref smokePool[smokeCursor];
            smokeCursor = (smokeCursor + 1) % smokePool.Length;
            s.Transform.position = pos;
            s.Transform.localScale = Vector3.one * scale;
            s.Transform.gameObject.SetActive(true);
            s.StartScale = scale;
            s.Age = 0f;
            s.Life = 0.34f;
            s.Active = true;
        }

        private void UpdateSmoke(float dt)
        {
            for (int i = 0; i < smokePool.Length; i++)
            {
                ref var s = ref smokePool[i];
                if (!s.Active) continue;
                s.Age += dt;
                float p = s.Age / s.Life;
                if (p >= 1f)
                {
                    s.Active = false;
                    s.Transform.gameObject.SetActive(false);
                    continue;
                }
                s.Transform.localScale = Vector3.one * Mathf.Lerp(s.StartScale, s.StartScale * 2.1f, p);
                Color c = new Color(0.85f, 0.90f, 0.96f, (1f - p) * 0.55f);
                s.Props.SetColor(BaseColorId, c);
                s.Props.SetColor(LegacyColorId, c);
                s.Renderer.SetPropertyBlock(s.Props);
            }
        }

        private void PlaceArcMissile(Transform missile, Vector3 start3D, Vector3 end3D, float progress, float arcHeight, Vector3 lateralOffset, bool emitSmoke)
        {
            Vector3 mid = (start3D + end3D) * 0.5f + Vector3.up * arcHeight + lateralOffset;
            float inv = 1f - progress;
            Vector3 pos = inv * inv * start3D + 2f * inv * progress * mid + progress * progress * end3D;
            Vector3 tangent = 2f * inv * (mid - start3D) + 2f * progress * (end3D - mid);
            Quaternion rot = tangent.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(tangent) : Quaternion.identity;
            missile.SetPositionAndRotation(pos, rot);
            if (emitSmoke) EmitSmoke(pos - tangent.normalized * 0.35f, 0.16f);
        }

        public void Draw(in FlightSnapshot state, Vector3 position, Vector3 weaponMuzzleWorld, Vector3 shipRight, PatrolPresentation patrols = null)
        {
            float dt = Time.deltaTime;
            impacts.Update(dt);
            UpdateSmoke(dt);
            smokeTimer -= dt;
            bool emitSmokeTick = smokeTimer <= 0f;
            if (emitSmokeTick) smokeTimer = 0.055f;

            bool manualMissile = railguns.Length > 0 && railguns[0] != null && railguns[0].kind == WeaponKind.Missile;
            UpdateShell(state, weaponMuzzleWorld, manualMissile, emitSmokeTick);

            for (int i = 0; i < railShells.Length; i++)
            {
                var rail = state.Rails[i];
                bool newShot = lastShots[i] != rail.Sequence && rail.Sequence > 0;
                float age = lastShots[i] == rail.Sequence ? Mathf.Max(rail.Age, railAges[i] + dt) : rail.Age;
                lastShots[i] = rail.Sequence;
                railAges[i] = age;

                bool incoming = i >= railguns.Length;
                var gun = !incoming ? railguns[i] : null;
                float travel = incoming ? rail.Travel : gun != null ? gun.travel : 0f;
                bool visible = rail.Sequence > 0 && age < travel && travel > .001f;
                bool isMissile = !incoming && gun != null && gun.kind == WeaponKind.Missile;

                if (newShot)
                {
                    if (incoming)
                    {
                        int mobIndex = i - railguns.Length;
                        var m = patrols != null && mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length ? patrols.Model(mobIndex) : null;
                        float mobY = mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length ? state.Contacts.Mobs[mobIndex].Altitude : position.y;
                        cachedStart3D[i] = m != null ? m.position + Vector3.up * 0.25f : new Vector3(rail.Origin.x, mobY + 0.25f, rail.Origin.y);
                    }
                    else
                    {
                        float lat = (i - (railguns.Length - 1) * 0.5f) * 0.42f;
                        cachedStart3D[i] = weaponMuzzleWorld + shipRight * lat;
                    }
                }

                if (wasVisible[i] && !visible)
                    impacts.Spawn(lastRailEnd[i], isMissile ? 1.85f : 0.95f,
                        incoming ? new Color(1f, 0.45f, 0.2f) : isMissile ? new Color(1f, 0.68f, 0.22f) : new Color(0.45f, 0.96f, 1f));
                wasVisible[i] = visible;

                if (newShot && !incoming && audio != null)
                {
                    var clip = gun != null && gun.shotSound != null ? gun.shotSound
                        : (isMissile ? missileClip : fallbackShotClip);
                    audio.Play(clip, isMissile ? 0.34f : 0.26f);
                }

                var projectile = railShells[i];
                projectile.gameObject.SetActive(visible && !isMissile);

                if (!incoming && missileSalvos[i] != null)
                {
                    int salvoCount = isMissile && visible ? Mathf.Clamp(gun.salvoCount, 1, MaxSalvo) : 0;
                    for (int s = 0; s < MaxSalvo; s++)
                    {
                        var m = missileSalvos[i][s];
                        bool showM = s < salvoCount;
                        if (m.gameObject.activeSelf != showM) m.gameObject.SetActive(showM);
                    }
                    if (isMissile && visible)
                    {
                        int row = state.Contacts.Row(rail.Target);
                        bool liveMob = row > 0 && state.Contacts.Mobs[row - 1].Id != 0;
                        float endY = liveMob ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                        Vector2 end2D = liveMob ? state.Contacts.Mobs[row - 1].Position : rail.End;
                        Vector3 start3D = cachedStart3D[i];
                        Vector3 end3D = new(end2D.x, endY, end2D.y);
                        lastRailEnd[i] = end3D;
                        Vector3 right = Vector3.Cross(Vector3.up, (end3D - start3D).normalized);
                        float progress = Mathf.Clamp01(age / travel);
                        float arcH = Mathf.Max(1.0f, gun.arcHeight);
                        float spread = Mathf.Max(0.35f, gun.lateralSpread);
                        for (int s = 0; s < salvoCount; s++)
                        {
                            float side = salvoCount == 1 ? 0f : (s - (salvoCount - 1) * 0.5f);
                            Vector3 lat = right * (side * spread) + Vector3.up * (Mathf.Abs(side) * 0.4f);
                            PlaceArcMissile(missileSalvos[i][s], start3D, end3D, progress, arcH, lat, emitSmokeTick && s == 0);
                        }
                        continue;
                    }
                }

                if (!visible) continue;
                float prog = Mathf.Clamp01(age / travel);
                float ey;
                if (incoming)
                {
                    if (rail.Target != 0) rail.End = new Vector2(position.x, position.z);
                    ey = rail.Target != 0 ? position.y + .35f : position.y;
                }
                else
                {
                    int row = state.Contacts.Row(rail.Target);
                    ey = row > 0 ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                }

                Vector3 s3D = cachedStart3D[i];
                Vector3 e3D = new(rail.End.x, ey, rail.End.y);
                lastRailEnd[i] = e3D;
                Vector3 delta = e3D - s3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                projectile.SetPositionAndRotation(Vector3.Lerp(s3D, e3D, prog), rot);
            }
        }

        private void UpdateShell(in FlightSnapshot state, Vector3 weaponMuzzleWorld, bool asMissileSalvo, bool emitSmokeTick)
        {
            bool newShot = displayedShot != state.ShotId && state.ShotId != 0;
            if (newShot) cachedManualStart3D = weaponMuzzleWorld;
            if (displayedShot != state.ShotId)
            {
                displayedShot = state.ShotId;
                shellAge = state.ShotAge;
            }
            else
                shellAge = Mathf.Max(state.ShotAge, shellAge + Time.deltaTime);

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime && state.ShotFlightTime > .001f;
            if (wasManualVisible && !visible)
                impacts.Spawn(lastManualEnd, asMissileSalvo ? 1.85f : 1.0f, asMissileSalvo ? new Color(1f, 0.68f, 0.22f) : new Color(0.45f, 0.96f, 1f));
            wasManualVisible = visible;

            if (newShot && audio != null)
                audio.Play(asMissileSalvo ? missileClip : fallbackShotClip, asMissileSalvo ? 0.42f : 0.34f);

            shell.gameObject.SetActive(visible && !asMissileSalvo);
            int salvoCount = visible && asMissileSalvo ? 3 : 0;
            for (int s = 0; s < MaxSalvo; s++)
            {
                var m = manualSalvo[s];
                bool showM = s < salvoCount;
                if (m.gameObject.activeSelf != showM) m.gameObject.SetActive(showM);
            }
            if (!visible) return;

            float progress = Mathf.Clamp01(shellAge / state.ShotFlightTime);
            Vector3 start3D = cachedManualStart3D;
            Vector3 end3D = new(state.ShotEnd.x, state.ShotEndY, state.ShotEnd.y);
            lastManualEnd = end3D;
            if (asMissileSalvo)
            {
                Vector3 right = Vector3.Cross(Vector3.up, (end3D - start3D).normalized);
                for (int s = 0; s < salvoCount; s++)
                {
                    float side = s - 1f;
                    PlaceArcMissile(manualSalvo[s], start3D, end3D, progress, 1.8f, right * (side * 0.7f), emitSmokeTick && s == 1);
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
