using UnityEngine;

namespace SpaceMMO
{
    [DisallowMultipleComponent]
    public sealed class ShipExteriorLayout : MonoBehaviour
    {
        [Tooltip("Точка на корпусе, соответствующая Bridge Origin в интерьере. Синяя ось Z смотрит вперёд.")]
        public Transform bridgeAnchor;
        [Tooltip("Положение камеры ручной пушки. Если пусто, используется стандартная позиция «Искры».")]
        public Transform gunView;
        [Tooltip("Визуальный узел турели/ракетной установки на корпусе, который поворачивается за прицелом.")]
        public Transform turretMount;
        [Tooltip("Слоты установки орудий на корпусе (по порядку weaponSlots 0..N-1).")]
        public Transform[] weaponMounts;
        [Tooltip("Модули двигателей корабля с эффектом тяги.")]
        public EngineThrusterEffect[] thrusters;

        private RailgunConfig[] mountedConfigs;
        private GameObject[] mountedPrefabs;
        private Transform[] mountedVisuals;
        private Transform[] mountedMuzzles;
        private bool syncedOnce;

        public int WeaponMountCount => weaponMounts != null ? weaponMounts.Length : 0;

        /// <summary>
        /// Синхронизирует 3D-модели орудий на узлах подвески с текущим оснащением корабля.
        /// </summary>
        internal void SyncWeapons(RailgunConfig[] equipped)
        {
            if (weaponMounts == null || weaponMounts.Length == 0) return;
            int n = weaponMounts.Length;
            if (mountedConfigs == null || mountedConfigs.Length != n)
            {
                mountedConfigs = new RailgunConfig[n];
                mountedPrefabs = new GameObject[n];
                mountedVisuals = new Transform[n];
                mountedMuzzles = new Transform[n];
                syncedOnce = false;
            }

            for (int i = 0; i < n; i++)
            {
                Transform mount = weaponMounts[i];
                if (mount == null) continue;

                RailgunConfig gun = equipped != null && i < equipped.Length ? equipped[i] : null;
                GameObject desiredPrefab = ResolvePrefabForMount(gun, mount);

                if (syncedOnce && mountedConfigs[i] == gun && mountedPrefabs[i] == desiredPrefab)
                    continue;

                mountedConfigs[i] = gun;
                mountedPrefabs[i] = desiredPrefab;

                Transform reusable = FindMatchingChild(mount, desiredPrefab);
                for (int c = mount.childCount - 1; c >= 0; c--)
                {
                    Transform child = mount.GetChild(c);
                    if (child == gunView || child == reusable) continue;
                    Destroy(child.gameObject);
                }

                if (desiredPrefab == null)
                {
                    mountedVisuals[i] = null;
                    mountedMuzzles[i] = null;
                    continue;
                }

                Transform visual = reusable != null
                    ? reusable
                    : Instantiate(desiredPrefab, mount, false).transform;
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one;
                StripColliders(visual);

                mountedVisuals[i] = visual;
                mountedMuzzles[i] = ResolveMuzzle(visual);
            }
            syncedOnce = true;
        }

        internal Vector3 GetMuzzleWorld(int slotIndex, Vector3 fallback)
        {
            if (weaponMounts != null && slotIndex >= 0 && slotIndex < weaponMounts.Length)
            {
                if (mountedMuzzles != null && slotIndex < mountedMuzzles.Length && mountedMuzzles[slotIndex] != null)
                    return mountedMuzzles[slotIndex].position;
                if (weaponMounts[slotIndex] != null)
                    return weaponMounts[slotIndex].position + weaponMounts[slotIndex].forward * 0.7f;
            }
            return fallback;
        }

        internal Vector3 GetMuzzleForward(int slotIndex, Vector3 fallbackForward)
        {
            if (weaponMounts != null && slotIndex >= 0 && slotIndex < weaponMounts.Length)
            {
                if (mountedMuzzles != null && slotIndex < mountedMuzzles.Length && mountedMuzzles[slotIndex] != null)
                    return mountedMuzzles[slotIndex].forward;
                if (weaponMounts[slotIndex] != null)
                    return weaponMounts[slotIndex].forward;
            }
            return fallbackForward;
        }

        internal Vector3 GetManualMuzzleWorld(int shotId, Vector3 fallback)
        {
            if (weaponMounts == null || weaponMounts.Length == 0) return fallback;
            int count = 0;
            for (int i = 0; i < weaponMounts.Length; i++)
                if (mountedMuzzles != null && i < mountedMuzzles.Length && mountedMuzzles[i] != null) count++;
            if (count == 0) return fallback;

            int targetOrdinal = Mathf.Abs(shotId) % count;
            int seen = 0;
            for (int i = 0; i < weaponMounts.Length; i++)
            {
                if (mountedMuzzles[i] == null) continue;
                if (seen == targetOrdinal) return mountedMuzzles[i].position;
                seen++;
            }
            return fallback;
        }

        internal void AimWeapons(in FlightSnapshot state, bool sightActive, Quaternion sightAimRot, Transform shipRoot, float dt)
        {
            if (weaponMounts == null || weaponMounts.Length == 0 || shipRoot == null) return;
            float blend = 1f - Mathf.Exp(-10f * Mathf.Max(dt, 0.001f));
            Vector3 sightDir = sightAimRot * Vector3.forward;

            for (int i = 0; i < weaponMounts.Length; i++)
            {
                Transform mount = weaponMounts[i];
                if (mount == null) continue;

                bool hasTarget = false;
                Vector3 worldDir = shipRoot.forward;
                if (sightActive)
                {
                    worldDir = sightDir;
                    hasTarget = true;
                }
                else if (i < state.Rails.Length && state.Rails[i].Target != 0)
                {
                    int row = state.Contacts.Row(state.Rails[i].Target);
                    if (row > 0 && state.Contacts.Mobs[row - 1].Id != 0)
                    {
                        var mob = state.Contacts.Mobs[row - 1];
                        Vector3 aimWorld = new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);
                        Vector3 delta = aimWorld - mount.position;
                        if (delta.sqrMagnitude > 0.01f)
                        {
                            worldDir = delta.normalized;
                            hasTarget = true;
                        }
                    }
                }

                Quaternion targetLocal = Quaternion.identity;
                if (hasTarget)
                {
                    Vector3 localDir = shipRoot.InverseTransformDirection(worldDir);
                    if (localDir.sqrMagnitude > 0.0001f)
                    {
                        localDir.Normalize();
                        float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                        float pitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                        bool dorsal = Mathf.Abs(mount.localPosition.x) < 0.6f && mount.localPosition.y > 0.8f;
                        float maxYaw = dorsal ? 95f : 34f;
                        yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
                        pitch = Mathf.Clamp(pitch, -18f, 28f);
                        targetLocal = Quaternion.Euler(pitch, yaw, 0f);
                    }
                }

                mount.localRotation = Quaternion.Slerp(mount.localRotation, targetLocal, blend);
            }
        }

        private static GameObject ResolvePrefabForMount(RailgunConfig gun, Transform mount)
        {
            if (gun == null) return null;
            bool leftSide = mount.localPosition.x < -0.05f;
            if (leftSide && gun.mirroredWeaponPrefab != null) return gun.mirroredWeaponPrefab;
            if (gun.weaponPrefab != null) return gun.weaponPrefab;
            return null;
        }

        private static Transform FindMatchingChild(Transform mount, GameObject desiredPrefab)
        {
            if (desiredPrefab == null) return null;
            for (int i = 0; i < mount.childCount; i++)
            {
                Transform c = mount.GetChild(i);
                if (c.name == desiredPrefab.name || c.name.StartsWith(desiredPrefab.name + "("))
                    return c;
            }
            return null;
        }

        private static void StripColliders(Transform root)
        {
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                Destroy(col);
        }

        private static Transform ResolveMuzzle(Transform visual)
        {
            Transform explicitMuzzle = FindChildRecursive(visual, "Muzzle");
            if (explicitMuzzle != null) return explicitMuzzle;

            float maxZ = 0.8f;
            var filters = visual.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh == null) continue;
                Vector3 localMax = visual.InverseTransformPoint(
                    filters[i].transform.TransformPoint(new Vector3(0f, 0f, filters[i].sharedMesh.bounds.max.z)));
                if (localMax.z > maxZ) maxZ = localMax.z;
            }
            var muzzleGo = new GameObject("Muzzle");
            muzzleGo.transform.SetParent(visual, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0f, maxZ);
            return muzzleGo.transform;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
