using UnityEngine;
using static UnityEngine.Object;

namespace SpaceMMO
{
    // One local hull per flight. Scene objects remain the fallback for incomplete prefabs.
    internal sealed class ShipAssembly
    {
        private readonly CharacterController player;
        private readonly EngineThrusterEffect[] shipThrusters;
        public Transform Ship { get; }
        public Transform Bridge { get; }
        public ShipExteriorLayout Exterior { get; }
        public ShipInteriorLayout Interior { get; }
        public int WeaponRevision { get; private set; } = int.MinValue;

        public ShipAssembly(HullDefinition hull, Transform ship, Transform bridgeInterior,
            CharacterController player, Transform otherCrew, Camera windowCamera)
        {
            this.player = player;
            if (hull.hullModel != null)
            {
                Transform previous = ship;
                ship = Instantiate(hull.hullModel, previous.position, previous.rotation, previous.parent).transform;
                ship.localScale *= SpaceScaleCatalog.ScaleForRadius(hull.hullModel.transform, hull.visualRadius);
                if (windowCamera != null && windowCamera.transform.IsChildOf(previous))
                    windowCamera.transform.SetParent(ship, true);
                previous.gameObject.SetActive(false);
            }
            Ship = ship;
            Bridge = bridgeInterior;
            Exterior = ship.GetComponent<ShipExteriorLayout>();
            shipThrusters = Exterior != null && Exterior.thrusters != null && Exterior.thrusters.Length > 0
                ? Exterior.thrusters
                : ship.GetComponentsInChildren<EngineThrusterEffect>(true);

            if (hull.interiorPrefab == null) return;
            if (!hull.interiorPrefab.TryGetComponent<ShipInteriorLayout>(out var layout) || layout.captainConsole == null)
            {
                Debug.LogWarning("Интерьер корпуса требует ShipInteriorLayout и точки пульта капитана. Используется мостик сцены.", hull);
                return;
            }

            Transform sceneBridge = bridgeInterior;
            Interior = Instantiate(layout, sceneBridge.position, sceneBridge.rotation, sceneBridge.parent);
            Bridge = Interior.transform;
            player.transform.SetParent(Bridge, false);
            otherCrew.SetParent(Bridge, false);
            SetInteriorSpawn(Interior.playerSpawn);
            sceneBridge.gameObject.SetActive(false);
        }

        public void SpawnGuest()
        {
            player.enabled = false;
            if (Interior != null)
                SetInteriorSpawn(Interior.guestSpawn != null ? Interior.guestSpawn : Interior.playerSpawn);
            else
                player.transform.localPosition = new Vector3(1.5f, 0.03f, -2f);
            player.enabled = true;
        }

        private void SetInteriorSpawn(Transform point)
        {
            if (point == null) return;
            bool enabledBefore = player.enabled;
            player.enabled = false;
            player.transform.SetPositionAndRotation(point.position, point.rotation);
            player.enabled = enabledBefore;
        }

        public void SetThrust(float thrust)
        {
            for (int i = 0; i < shipThrusters.Length; i++)
                if (shipThrusters[i]) shipThrusters[i].SetThrust(thrust);
        }

        public static RailgunConfig[] ResolveStartingWeapons(HullDefinition hull, ItemDefinition[] startingWeapons, RailgunConfig[] railguns)
        {
            var resolved = new RailgunConfig[hull.weaponSlots];
            bool usesItems = startingWeapons != null && startingWeapons.Length > 0;
            for (int i = 0; i < resolved.Length; i++)
            {
                if (usesItems)
                {
                    var item = i < startingWeapons.Length ? startingWeapons[i] : null;
                    if (item != null && item.slot == ItemSlot.Weapon)
                        resolved[i] = item.weapon;
                }
                else if (railguns != null && i < railguns.Length)
                    resolved[i] = railguns[i];
            }
            return resolved;
        }

        // Update in place: combat, HUD and projectile rendering share this slot array.
        public float SyncWeapons(ushort[] weaponCodes, int revision, Goods goods, RailgunConfig[] railguns)
        {
            float maxEquippedRange = 0f;
            if (weaponCodes != null && railguns != null && goods != null)
            {
                int count = Mathf.Min(railguns.Length, weaponCodes.Length);
                for (int i = 0; i < count; i++)
                {
                    railguns[i] = goods[weaponCodes[i]]?.weapon;
                    if (railguns[i] != null && railguns[i].range > maxEquippedRange)
                        maxEquippedRange = railguns[i].range;
                }
            }
            Exterior?.SyncWeapons(railguns);
            WeaponRevision = revision;
            return maxEquippedRange;
        }

        public static GameObject FindMissileProjectilePrefab(RailgunConfig[] railguns, Goods goods)
        {
            if (railguns != null)
            {
                for (int i = 0; i < railguns.Length; i++)
                    if (railguns[i] != null && railguns[i].kind == WeaponKind.Missile && railguns[i].projectilePrefab != null)
                        return railguns[i].projectilePrefab;
            }
            if (goods != null)
            {
                for (int c = 1; c < 256; c++)
                {
                    var item = goods[c];
                    if (item == null) break;
                    if (item.weapon != null && item.weapon.kind == WeaponKind.Missile && item.weapon.projectilePrefab != null)
                        return item.weapon.projectilePrefab;
                }
            }
            return null;
        }

        public Vector3 ComputeVisualCenter()
        {
            if (Ship == null) return Vector3.zero;
            var b = new Bounds(Ship.position, Vector3.zero);
            bool has = false;
            foreach (var r in Ship.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.GetComponent<ShipShieldEffect>() != null) continue;
                string n = r.name;
                if (n.Contains("CoreFlame") || n.Contains("OuterPlume") || n.Contains("GlowHalo")) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return has ? Ship.InverseTransformPoint(b.center) : Vector3.zero;
        }
    }
}
