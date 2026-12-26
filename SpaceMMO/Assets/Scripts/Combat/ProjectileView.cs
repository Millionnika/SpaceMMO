using UnityEngine;

namespace SpaceMMO
{
    /// <summary>
    /// Отрисовка выстрелов строго из стволов орудий корабля и спиральных ракетных залпов в стиле EVE Online.
    /// Работает на предварительно выделенных пулах без лагов TrailRenderer и runtime Instantiate.
    /// </summary>
    internal sealed class ProjectileView
    {
        private const int MaxSalvo = 8;
        private const int SmokePoolSize = 192;

        private struct SmokePuff
        {
            public Transform Transform;
            public Renderer Renderer;
            public MaterialPropertyBlock Props;
            public Color StartColor;
            public float Age;
            public float Life;
            public Vector3 StartScale;
            public bool Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        private readonly Transform shell;
        private readonly Renderer[] shellRenderers;
        private readonly RailgunConfig[] railguns;
        private readonly Transform[] railShells;
        private readonly Renderer[][] railRenderers;
        private readonly MaterialPropertyBlock propBlock = new();
        private readonly Vector3[] lastRailEnd;
        private readonly Vector3[] cachedStart3D;
        private readonly Vector3[] cachedLaunchDir;
        private readonly bool[] wasVisible;
        private readonly bool[] wasHitShot;
        private readonly uint[] multiTargetBuf = new uint[RailState.MaxMultiTargets];
        private readonly Transform[][] missileSalvos;
        private readonly Transform[] manualSalvo;
        private readonly float[] railAges;
        private readonly int[] lastShots;
        private readonly AudioClip fallbackShotClip, missileClip;
        private readonly CombatAudio audio;
        private readonly ImpactVfx impacts;
        private struct RemoteBolt
        {
            public Transform Model;
            public PrototypeNetwork.PeerShot Shot;
        }
        private readonly RemoteBolt[] remote = new RemoteBolt[256];
        private readonly Material remoteMaterial;
        private int remoteCount;
        private static readonly Color PeerColor = new Color(.3f, .95f, 1f);

        private PrototypeNetwork peerSource;

        private bool TryPeerPosition(uint id, out Vector3 position)
        {
            if (peerSource && id != 0)
                for (int i = 0; i < peerSource.PeerCount; i++)
                {
                    var pilot = peerSource.Peers[i];
                    if (pilot.Id != id) continue;
                    position = new Vector3(pilot.Position.x, pilot.Altitude, pilot.Position.y);
                    return true;
                }
            position = default;
            return false;
        }

        public void DrawPeers(PrototypeNetwork network)
        {
            peerSource = network;
            int count = network.PeerCount == 0 ? 0 : network.PeerShotCount;
            for (int i = 0; i < Mathf.Max(count, remoteCount); i++)
            {
                ref var bolt = ref remote[i];
                var previous = bolt.Shot;
                var shot = i < count ? network.PeerShots[i] : default;
                bool same = shot.Source == previous.Source && shot.Slot == previous.Slot && shot.Sequence == previous.Sequence;
                if (!same && previous.Source != 0 && previous.Age + .08f >= previous.Duration && network.PeerCount > 0)
                    impacts.Spawn(previous.End, .8f, PeerColor);
                if (same) shot.Age = Mathf.Max(previous.Age + Time.deltaTime, shot.Age);
                bolt.Shot = shot;
                if (shot.Source == 0 || shot.Age >= shot.Duration)
                {
                    if (bolt.Model && bolt.Model.gameObject.activeSelf) bolt.Model.gameObject.SetActive(false);
                    continue;
                }
                if (!bolt.Model)
                {
                    bolt.Model = Object.Instantiate(shell, shell.parent);
                    ConfigureBolt(bolt.Model, remoteMaterial);
                    ApplyBoltStyle(bolt.Model.GetComponentsInChildren<Renderer>(true),bolt.Model,PeerColor,1f);
                }
                if (!bolt.Model.gameObject.activeSelf) bolt.Model.gameObject.SetActive(true);
                Vector3 delta = shot.End - shot.Start;
                bolt.Model.SetPositionAndRotation(Vector3.Lerp(shot.Start,shot.End,shot.Age / shot.Duration),
                    delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity);
            }
            remoteCount = count;
        }
        private readonly SmokePuff[] smokePool;
        private readonly Color enemyColor = new Color(1.0f, 0.42f, 0.18f, 1.0f);
        private int smokeCursor;
        private float smokeTimer;
        private int displayedShot;
        private float shellAge;
        private bool wasManualVisible;
        private bool wasManualHit;
        private Vector3 lastManualEnd;
        private Vector3 cachedManualStart3D;
        private Vector3 cachedManualDir = Vector3.forward;

        public ProjectileView(Transform parent, Transform shell, Material incomingMaterial, RailgunConfig[] railguns,
            int count, CombatAudio audio = null, AudioClip railClip = null, AudioClip missileClip = null, GameObject missilePrefab = null)
        {
            this.shell = shell;
            this.railguns = railguns;
            this.audio = audio;
            fallbackShotClip = railClip;
            this.missileClip = missileClip;
            impacts = new ImpactVfx(parent, 28);

            var boltMat = CreateUnlitMaterial(parent, Color.white);
            remoteMaterial = boltMat;
            ConfigureBolt(shell, boltMat);
            shellRenderers = shell.GetComponentsInChildren<Renderer>(true);

            int total = railguns.Length + count;
            railShells = new Transform[total];
            railRenderers = new Renderer[total][];
            lastRailEnd = new Vector3[total];
            cachedStart3D = new Vector3[total];
            cachedLaunchDir = new Vector3[total];
            wasVisible = new bool[total];
            wasHitShot = new bool[total];
            missileSalvos = new Transform[railguns.Length][];
            railAges = new float[total];
            lastShots = new int[total];
            for (int i = 0; i < total; i++)
            {
                railShells[i] = Object.Instantiate(shell, parent);
                ConfigureBolt(railShells[i], boltMat);
                railRenderers[i] = railShells[i].GetComponentsInChildren<Renderer>(true);
            }

            Material missileBodyMat = CreateUnlitMaterial(parent, new Color(0.88f, 0.92f, 0.98f, 1f));
            Material missileFlareMat = CreateUnlitMaterial(parent, new Color(1.0f, 0.68f, 0.22f, 1f));
            for (int i = 0; i < railguns.Length; i++)
            {
                GameObject prefab = railguns[i] != null && railguns[i].projectilePrefab != null
                    ? railguns[i].projectilePrefab
                    : missilePrefab;
                missileSalvos[i] = new Transform[MaxSalvo];
                for (int s = 0; s < MaxSalvo; s++)
                    missileSalvos[i][s] = CreateMissileVisual(parent, prefab, missileBodyMat, missileFlareMat);
            }

            manualSalvo = new Transform[MaxSalvo];
            GameObject manualPrefab = railguns.Length > 0 && railguns[0] != null && railguns[0].projectilePrefab != null
                ? railguns[0].projectilePrefab
                : missilePrefab;
            for (int s = 0; s < MaxSalvo; s++)
                manualSalvo[s] = CreateMissileVisual(parent, manualPrefab, missileBodyMat, missileFlareMat);

            smokePool = CreateSmokePool(parent);
        }

        private static Material CreateUnlitMaterial(Transform parent, Color color, bool transparent = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = RuntimeMaterials.Create(parent, shader);
            mat.SetColor(BaseColorId, color);
            mat.SetColor(LegacyColorId, color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return mat;
        }

        private static void ConfigureBolt(Transform bolt, Material mat)
        {
            bolt.localScale = new Vector3(0.20f, 0.20f, 2.25f);
            foreach (var r in bolt.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private void ApplyBoltStyle(Renderer[] renderers, Transform boltTransform, Color color, float scale)
        {
            boltTransform.localScale = new Vector3(0.20f * scale, 0.20f * scale, 2.25f * Mathf.Lerp(1f, scale, 0.85f));
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(LegacyColorId, color);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].SetPropertyBlock(propBlock);
        }

        private static Color ResolveBoltColor(RailgunConfig gun)
        {
            if (gun == null) return new Color(0.45f, 0.96f, 1.0f, 1.0f);
            return gun.projectileColor.a > 0.05f ? gun.projectileColor : new Color(0.45f, 0.96f, 1.0f, 1.0f);
        }

        private static float ResolveBoltScale(RailgunConfig gun) =>
            gun != null && gun.projectileScale > 0.1f ? gun.projectileScale : 1f;

        private static Transform CreateMissileVisual(Transform parent, GameObject missilePrefab, Material bodyMat, Material flareMat)
        {
            if (missilePrefab != null)
            {
                var inst = Object.Instantiate(missilePrefab, parent);
                inst.name = "Missile_EVE";
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    Object.Destroy(col);
                foreach (var mr in inst.GetComponentsInChildren<Renderer>(true))
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                inst.SetActive(false);
                return inst.transform;
            }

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
            var mat = CreateUnlitMaterial(parent, Color.white, transparent: true);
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

        private void EmitSmoke(Vector3 pos, Quaternion rot, Vector3 scale, Color startColor)
        {
            ref var s = ref smokePool[smokeCursor];
            smokeCursor = (smokeCursor + 1) % smokePool.Length;
            s.Transform.SetPositionAndRotation(pos, rot);
            s.Transform.localScale = scale;
            s.Transform.gameObject.SetActive(true);
            s.StartScale = scale;
            s.StartColor = startColor;
            s.Age = 0f;
            s.Life = 0.42f;
            s.Active = true;
        }

        private void UpdateSmoke(float dt)
        {
            Color tailFade = new Color(0.55f, 0.78f, 1.0f, 0f);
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
                float shrink = 1f - p * 0.72f;
                s.Transform.localScale = new Vector3(
                    s.StartScale.x * Mathf.Lerp(1f, 1.45f, p) * shrink,
                    s.StartScale.y * Mathf.Lerp(1f, 1.45f, p) * shrink,
                    s.StartScale.z * shrink);
                Color c = Color.Lerp(s.StartColor, tailFade, Mathf.Clamp01(p * 1.15f));
                c.a = (1f - p) * (1f - p) * s.StartColor.a;
                s.Props.SetColor(BaseColorId, c);
                s.Props.SetColor(LegacyColorId, c);
                s.Renderer.SetPropertyBlock(s.Props);
            }
        }

        private static Vector3 EvaluateEveMissileSpine(Vector3 start3D, Vector3 end3D, Vector3 launchDir,
            Vector3 right, Vector3 up, float progress, float arcHeight, float lateralFan, float phase, float turns, float swirlRadius)
        {
            Vector3 delta = end3D - start3D;
            float dist = Mathf.Max(2f, delta.magnitude);
            Vector3 dir = launchDir.sqrMagnitude > 0.001f ? launchDir.normalized : (delta / dist);

            // Кубическая кривая Безье: ракета вылетает из контейнера по направлению пусковой, набирает высоту, затем заходит на цель.
            Vector3 p1 = start3D + dir * Mathf.Clamp(dist * 0.26f, 1.3f, 4.8f)
                + up * (arcHeight * 0.58f) + right * lateralFan;
            Vector3 p2 = Vector3.Lerp(start3D, end3D, 0.70f)
                + up * (arcHeight * 0.72f) + right * (lateralFan * 0.42f);

            float u = 1f - progress;
            float uu = u * u;
            float tt = progress * progress;
            Vector3 spine = (uu * u) * start3D
                + (3f * uu * progress) * p1
                + (3f * u * tt) * p2
                + (tt * progress) * end3D;

            // Мягкая EVE-спираль: 0 у ствола и 0 при попадании, красивая завивка в полёте.
            float env = Mathf.Sin(progress * Mathf.PI);
            float amp = swirlRadius * env * Mathf.Sqrt(Mathf.Max(0f, env));
            float angle = phase + progress * turns * (Mathf.PI * 2f);
            Vector3 swirl = right * (Mathf.Cos(angle) * amp) + up * (Mathf.Sin(angle) * amp * 0.65f);
            return spine + swirl;
        }

        private void PlaceEveMissile(Transform missile, Vector3 start3D, Vector3 end3D, Vector3 launchDir,
            float progress, float arcHeight, float lateralFan, int slotSeed, int missileIdx, bool emitSmoke)
        {
            Vector3 chord = end3D - start3D;
            float dist = Mathf.Max(2f, chord.magnitude);
            Vector3 chordDir = chord / dist;
            Vector3 right = Vector3.Cross(Vector3.up, chordDir);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(chordDir, right).normalized;
            if (up.y < 0f) up = -up;

            float phase = missileIdx * 2.094f + slotSeed * 1.23f;
            float turns = 1.85f + (missileIdx % 2) * 0.40f;
            float swirlRadius = Mathf.Clamp(dist * 0.072f, 0.42f, 1.20f);

            Vector3 pos = EvaluateEveMissileSpine(start3D, end3D, launchDir, right, up, progress, arcHeight, lateralFan, phase, turns, swirlRadius);
            float nextP = Mathf.Min(1f, progress + 0.025f);
            Vector3 nextPos = nextP > progress + 0.001f
                ? EvaluateEveMissileSpine(start3D, end3D, launchDir, right, up, nextP, arcHeight, lateralFan, phase, turns, swirlRadius)
                : pos + (pos - EvaluateEveMissileSpine(start3D, end3D, launchDir, right, up, Mathf.Max(0f, progress - 0.025f), arcHeight, lateralFan, phase, turns, swirlRadius));

            Vector3 tangent = nextPos - pos;
            Quaternion rot = tangent.sqrMagnitude > 0.00005f
                ? Quaternion.LookRotation(tangent.normalized, Vector3.up)
                : Quaternion.identity;
            float env = Mathf.Sin(progress * Mathf.PI);
            float roll = Mathf.Sin(phase + progress * turns * Mathf.PI * 2f) * 24f * env;
            missile.SetPositionAndRotation(pos, rot * Quaternion.AngleAxis(roll, Vector3.forward));

            if (emitSmoke)
            {
                Color puffColor = Color.Lerp(new Color(1.0f, 0.82f, 0.42f, 0.72f), new Color(0.66f, 0.84f, 1.0f, 0.48f), Mathf.Clamp01(progress * 2.2f));
                EmitSmoke(pos - tangent.normalized * 0.48f, rot, new Vector3(0.11f, 0.11f, 0.44f), puffColor);
            }
        }

        public void Draw(in FlightSnapshot state, Vector3 position, Vector3 weaponMuzzleWorld, Vector3 shipForward,
            Vector3 shipRight, PatrolPresentation patrols = null, ShipExteriorLayout exteriorLayout = null)
        {
            float dt = Time.deltaTime;
            impacts.Update(dt);
            UpdateSmoke(dt);
            smokeTimer -= dt;
            bool emitSmokeTick = smokeTimer <= 0f;
            if (emitSmokeTick) smokeTimer = 0.020f;

            bool manualMissile = railguns.Length > 0 && railguns[0] != null && railguns[0].kind == WeaponKind.Missile;
            UpdateShell(state, weaponMuzzleWorld, shipForward, manualMissile, emitSmokeTick, exteriorLayout);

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
                Color boltColor = incoming ? enemyColor : ResolveBoltColor(gun);
                float boltScale = incoming ? 0.95f : ResolveBoltScale(gun);

                if (newShot)
                {
                    if (incoming)
                    {
                        int mobIndex = i - railguns.Length;
                        var m = patrols != null && mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length ? patrols.Model(mobIndex) : null;
                        float mobY = mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length ? state.Contacts.Mobs[mobIndex].Altitude : position.y;
                        if (m != null)
                        {
                            float side = (mobIndex % 2 == 0 ? 0.25f : -0.25f);
                            cachedStart3D[i] = m.position + m.forward * 0.75f + m.right * side + Vector3.up * 0.15f;
                            cachedLaunchDir[i] = m.forward;
                        }
                        else
                        {
                            cachedStart3D[i] = new Vector3(rail.Origin.x, mobY + 0.25f, rail.Origin.y);
                            cachedLaunchDir[i] = shipForward;
                        }
                    }
                    else
                    {
                        float fallbackLat = (i - (railguns.Length - 1) * 0.5f) * 0.42f;
                        Vector3 fallbackStart = weaponMuzzleWorld + shipRight * fallbackLat;
                        cachedStart3D[i] = exteriorLayout != null
                            ? exteriorLayout.GetMuzzleWorld(i, fallbackStart)
                            : fallbackStart;
                        cachedLaunchDir[i] = exteriorLayout != null
                            ? exteriorLayout.GetMuzzleForward(i, shipForward)
                            : shipForward;
                        impacts.Spawn(cachedStart3D[i], isMissile ? 0.52f : 0.42f * boltScale, boltColor);
                    }
                }

                if (wasVisible[i] && !visible && wasHitShot[i])
                    impacts.Spawn(lastRailEnd[i], isMissile ? 1.85f : 0.95f * boltScale, boltColor);
                wasVisible[i] = visible;
                if (visible)
                {
                    if (incoming || isMissile)
                    {
                        wasHitShot[i] = rail.Target != 0;
                    }
                    else if (rail.Target != 0)
                    {
                        int hitRow = state.Contacts.Row(rail.Target);
                        wasHitShot[i] = hitRow > 0 && (state.Contacts.Mobs[hitRow - 1].Position - rail.End).sqrMagnitude <= 2.25f * 2.25f;
                    }
                    else
                    {
                        wasHitShot[i] = false;
                    }
                }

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
                    int targetCount = 0;
                    int salvoCount = 0;
                    if (isMissile && visible)
                    {
                        for (int k = 0; k < RailState.MaxMultiTargets; k++)
                        {
                            uint tid = rail.GetTarget(k);
                            if (tid != 0) multiTargetBuf[targetCount++] = tid;
                        }
                        int desiredSalvo = targetCount > 1
                            ? Mathf.Max(gun.salvoCount, targetCount)
                            : gun.salvoCount;
                        salvoCount = Mathf.Clamp(desiredSalvo, 1, MaxSalvo);
                    }
                    for (int s = 0; s < MaxSalvo; s++)
                    {
                        var m = missileSalvos[i][s];
                        bool showM = s < salvoCount;
                        if (m.gameObject.activeSelf != showM) m.gameObject.SetActive(showM);
                    }
                    if (isMissile && visible)
                    {
                        Vector3 start3D = cachedStart3D[i];
                        float progress = Mathf.Clamp01(age / travel);
                        float arcH = Mathf.Max(1.2f, gun.arcHeight);
                        float spread = Mathf.Max(0.45f, gun.lateralSpread);
                        Vector3 launchDir = cachedLaunchDir[i];
                        for (int s = 0; s < salvoCount; s++)
                        {
                            uint tid = targetCount > 0 ? multiTargetBuf[s % targetCount] : rail.Target;
                            int row = state.Contacts.Row(tid);
                            bool liveMob = row > 0 && state.Contacts.Mobs[row - 1].Id != 0;
                            float endY = liveMob ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                            Vector2 end2D = liveMob ? state.Contacts.Mobs[row - 1].Position : rail.End;
                            Vector3 end3D = new(end2D.x, endY, end2D.y);
                            if (!liveMob && TryPeerPosition(tid, out var peerEnd)) end3D = peerEnd;
                            if (s == 0) lastRailEnd[i] = end3D;
                            float side = salvoCount == 1 ? 0f : (s - (salvoCount - 1) * 0.5f);
                            PlaceEveMissile(missileSalvos[i][s], start3D, end3D, launchDir, progress, arcH,
                                side * spread, i, s, emitSmokeTick);
                        }
                        continue;
                    }
                }

                if (!visible) continue;
                ApplyBoltStyle(railRenderers[i], projectile, boltColor, boltScale);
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
                    ey = row > 0 ? state.Contacts.Mobs[row - 1].Altitude :
                        TryPeerPosition(rail.Target, out var peerPoint) ? peerPoint.y : position.y;
                }

                Vector3 s3D = cachedStart3D[i];
                Vector3 e3D = new(rail.End.x, ey, rail.End.y);
                lastRailEnd[i] = e3D;
                Vector3 delta = e3D - s3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                projectile.SetPositionAndRotation(Vector3.Lerp(s3D, e3D, prog), rot);
            }
        }

        private void UpdateShell(in FlightSnapshot state, Vector3 weaponMuzzleWorld, Vector3 shipForward,
            bool asMissileSalvo, bool emitSmokeTick, ShipExteriorLayout exteriorLayout)
        {
            var primaryGun = railguns.Length > 0 ? railguns[0] : null;
            Color boltColor = ResolveBoltColor(primaryGun);
            float boltScale = ResolveBoltScale(primaryGun);

            bool newShot = displayedShot != state.ShotId && state.ShotId != 0;
            if (newShot)
            {
                cachedManualStart3D = exteriorLayout != null
                    ? exteriorLayout.GetManualMuzzleWorld(state.ShotId, weaponMuzzleWorld)
                    : weaponMuzzleWorld;
                int slotIdx = exteriorLayout != null && exteriorLayout.WeaponMountCount > 0
                    ? Mathf.Abs(state.ShotId) % exteriorLayout.WeaponMountCount
                    : 0;
                cachedManualDir = exteriorLayout != null
                    ? exteriorLayout.GetMuzzleForward(slotIdx, shipForward)
                    : shipForward;
                impacts.Spawn(cachedManualStart3D, asMissileSalvo ? 0.52f : 0.45f * boltScale, boltColor);
            }
            if (displayedShot != state.ShotId)
            {
                displayedShot = state.ShotId;
                shellAge = state.ShotAge;
            }
            else
                shellAge = Mathf.Max(state.ShotAge, shellAge + Time.deltaTime);

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime && state.ShotFlightTime > .001f;
            if (wasManualVisible && !visible && wasManualHit)
                impacts.Spawn(lastManualEnd, asMissileSalvo ? 1.85f : 1.0f * boltScale, boltColor);
            wasManualVisible = visible;
            if (visible)
            {
                if (asMissileSalvo) wasManualHit = true;
                else
                {
                    wasManualHit = false;
                    var mobs = state.Contacts.Mobs;
                    for (int m = 0; m < mobs.Length; m++)
                    {
                        if (mobs[m].Id == 0) continue;
                        Vector3 mp = new(mobs[m].Position.x, mobs[m].Altitude, mobs[m].Position.y);
                        if ((mp - lastManualEnd).sqrMagnitude <= 2.25f * 2.25f) { wasManualHit = true; break; }
                    }
                }
            }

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
                for (int s = 0; s < salvoCount; s++)
                {
                    float side = s - 1f;
                    PlaceEveMissile(manualSalvo[s], start3D, end3D, cachedManualDir, progress, 1.85f, side * 0.75f, 99, s, emitSmokeTick);
                }
            }
            else
            {
                ApplyBoltStyle(shellRenderers, shell, boltColor, boltScale);
                Vector3 delta = end3D - start3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                shell.SetPositionAndRotation(Vector3.Lerp(start3D, end3D, progress), rot);
            }
        }
    }
}
