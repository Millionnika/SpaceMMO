using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class PrototypeFlight
    {
        private FlightAuthority CreateShip(byte index, int ordinal)
        {
            var h = ownedHulls[index];
            var entry = sectorCatalogRoot.Entry(ordinal + (dedicated ? 0 : 1), out var spawn);
            var sim = new ShipSimulation(spawn, entry.heading, h.maxSpeed, h.acceleration, h.braking, h.turnRate,
                h.arrivalRadius, h.pilotPitchLimit, h.pilotBank);
            var layout = h.interiorPrefab != null ? h.interiorPrefab.GetComponent<ShipInteriorLayout>() : null;
            Vector2 Point(Transform station, int i)
            {
                if (layout == null) return baseStations[i];
                if (station == null) return Vector2.positiveInfinity;
                var p = layout.transform.InverseTransformPoint(station.position);
                return new Vector2(p.x, p.z);
            }
            var actor = new FlightAuthority(sim, Point(layout?.pilotConsole, 0), consoleRange,
                sector.size * .5f, CreatePatrol(drone), CreatePatrol(reserveDrone), world);
            actor.HullIndex = index;
            actor.CaptainConsole = Point(layout?.captainConsole, 2);
            var defense = Instantiate(shipDefense);
            defense.armor = h.armor;
            defense.shield = h.shield + baseShield;
            var guns = ShipAssembly.ResolveStartingWeapons(h, h.startingWeapons?.Length > 0 ? h.startingWeapons : defaultItems, railguns);
            actor.SetWeapons(Point(layout?.gunnerConsole, 1), new DroneCombat(defense, shellDamage, gunRange,
                fireInterval, shellTravelTime, guns, droneGun, alertRange));
            actor.Yard = Instantiate(cargoConfig);
            actor.Yard.ConfigureHold(h.cargoCapacity);
            actor.Cargo = new ShipCargo(actor.Yard);
            actor.GeneratorSlots = Mathf.Clamp(h.generalSlots, 0, byte.MaxValue);
            actor.JoinSector(network.Sectors.Get(sectorCatalogRoot));
            actor.Cargo.Initialize(goods, index, guns.Length);
            return actor;
        }

        private DefenseConfig[] PatrolTypes(SpawnLayout data)
        {
            var types = new DefenseConfig[data.Centers.Length];
            for (int i=0; i<types.Length; i++)
            {
                int tier = i*3 / Mathf.Max(1,data.Legacy/2);
                types[i] = tier == 0 ? droneDefense : tier == 1 ? escortDefense : heavyDefense;
            }
            return types;
        }

        private DefenseConfig StartingStats(SpawnLayout data)
        {
            if (data.Legacy == 0 || !startingMob || !startingMobPoint || !startingMob.prefab) return null;
            var first = Instantiate(droneDefense);
            first.armor = startingMob.armor;
            first.shield = startingMob.shield;
            first.rechargeDelay = startingMob.rechargeDelay;
            first.rechargePerSecond = startingMob.rechargePerSecond;
            return first;
        }

        private SectorInstance BuildSector(SectorDefinition layout)
        {
            var data = new SpawnLayout(layout.spawns, originalCenters);
            var types = PatrolTypes(data);
            var first = StartingStats(data);
            var patrols = new SectorPatrols(world.Ids,data.Centers,types,firstTemplate,secondTemplate,
                droneRespawnDelay,first ? CreatePatrol(startingMobPoint) : null,first,first ? startingMob : null,
                patrolMotion,droneGun,alertRange,patrolMobs,data,layout.size*.5f);
            var bodies = SectorScene.CreateSimulationBodies(layout, network.transform);
            patrols.SetBodies(bodies);
            patrols.Capture(world.Combat.FlightTime);
            return new SectorInstance { Layout=layout, Patrols=patrols, Bodies=bodies, First=first ? startingMob : null,
                SensorRange=sensorRange, Spawns=data, StartingDefense=first };
        }

        private void BeginFlight()
        {
            cameras.SetMenuClearCamera(false);
            hudRoot ??= GameObject.Find("Prototype HUD");
            if (hudRoot != null) hudRoot.SetActive(true);
            transform.Find("Control Hints HUD")?.gameObject.SetActive(true);
            if (hull == null)
            {
                Debug.LogError("PrototypeFlight: не назначен корпус корабля (HullDefinition).", this);
                enabled = false;
                return;
            }
            defaultItems = startingWeapons;
            baseStations = new[] { StationPoint(console), StationPoint(gunConsole), StationPoint(captainConsole) };
            if (!dedicated) fleetView = new FleetView(ownedHulls, ship);
            assembly = new ShipAssembly(hull, ship, bridgeInterior, player, otherCrew, windowCamera);
            ship = assembly.Ship;
            bridgeInterior = assembly.Bridge;
            if (assembly.Interior != null)
            {
                console = assembly.Interior.pilotConsole;
                gunConsole = assembly.Interior.gunnerConsole;
                captainConsole = assembly.Interior.captainConsole;
            }
            stations = new BridgeStations(player.transform, console, gunConsole, captainConsole, consoleRange);
            cameras.Bind(ship, bridgeInterior, assembly.Interior, assembly.Exterior, sector);
            if (hull.startingWeapons != null && hull.startingWeapons.Length > 0)
                startingWeapons = hull.startingWeapons;
            railguns = ShipAssembly.ResolveStartingWeapons(hull, startingWeapons, railguns);
            var startingEquipment = shipDefense;
            baseShield = startingEquipment != null ? startingEquipment.shield : 0;
            if (startingEquipment != null)
            {
                shipDefense = Instantiate(startingEquipment);
                shipDefense.armor = hull.armor;
                shipDefense.shield = hull.shield + startingEquipment.shield;
            }
            else
            {
                shipDefense = ScriptableObject.CreateInstance<DefenseConfig>();
                shipDefense.armor = hull.armor;
                shipDefense.shield = hull.shield;
            }

            Vector3 position = ship.position;
            var simulation = new ShipSimulation(new Vector2(position.x, position.z), ship.eulerAngles.y,
                hull.maxSpeed, hull.acceleration, hull.braking, hull.turnRate, hull.arrivalRadius,
                hull.pilotPitchLimit, hull.pilotBank);
            simulation.Inertia = Mathf.Clamp(0.24f + (1f - Mathf.Clamp01(hull.turnRate / 160f)) * 0.42f, 0.24f, 0.62f);
            var firstPatrol = firstTemplate = CreatePatrol(drone);
            var secondPatrol = secondTemplate = CreatePatrol(reserveDrone);
            var authority = new FlightAuthority(simulation, StationPoint(console),
                consoleRange, sector.size * .5f, firstPatrol, secondPatrol);
            authority.CaptainConsole = StationPoint(captainConsole);
            var primaryGun = railguns != null && railguns.Length > 0 ? railguns[0] : null;
            bool missileShip = primaryGun != null && primaryGun.kind == WeaponKind.Missile;
            int manualDmg = missileShip ? primaryGun.damage * Mathf.Max(1, primaryGun.salvoCount) : shellDamage;
            float manualRange = missileShip ? primaryGun.range : gunRange;
            float manualInterval = missileShip ? primaryGun.reload : fireInterval;
            float manualTravel = missileShip ? primaryGun.travel : shellTravelTime;
            gunRange = manualRange;
            authority.SetWeapons(StationPoint(gunConsole), new DroneCombat(
                shipDefense, manualDmg, manualRange, manualInterval, manualTravel, railguns, droneGun, alertRange));
            int count = patrolCenters.Length * 2;
            displayedContacts = new SectorContactsView(count);
            patrolTypes = PatrolTypes(spawnLayout);
            startingDefense = StartingStats(spawnLayout);
            if (resuming)
            {
                Destroy(shipDefense);
                world = authority = network.LocalShip;
                cargoConfig = world.Yard;
                shipDefense = world.Combat.Definition;
                network.Rebind(CreateShip, BuildSector);
            }
            else
            {
                world = authority;
                cargoConfig = Instantiate(cargoConfig);
                cargoConfig.ConfigureHold(hull.cargoCapacity);
                authority.Cargo = new ShipCargo(cargoConfig);
                authority.Yard = cargoConfig;
                authority.GeneratorSlots = Mathf.Clamp(hull.generalSlots, 0, byte.MaxValue);
                authority.HullIndex = (byte)System.Array.IndexOf(ownedHulls, hull);
                authority.Cargo.Initialize(goods, authority.HullIndex, railguns.Length);
                var registry = new SectorRegistry(sectorCatalogRoot,originalCenters.Length) { Create = BuildSector };
                authority.JoinSector(registry.Get(sector));
                registry.StartSimulation();
                if (profile != null)
                {
                    authority.LoadProfile(profile);
                    profile.RestoreLocation(authority,registry);
                    profile.Flush(authority, true);
                }
                network.Initialize(authority, ownedHulls, CreateShip, dedicated, minimap.MaxViewRadius, registry);
            }
            if (dedicated)
            {
                ready = true;
                return;
            }
            combatAudio = new CombatAudio(transform);
            playerShield = ShipShieldEffect.Attach(ship, hostile: false, shipDefense.shield);
            SyncEquippedWeaponsVisuals(authority.Cargo.Weapons, authority.Cargo.Revision);
            GameObject missilePrefab = ShipAssembly.FindMissileProjectilePrefab(railguns, goods);
            projectiles = new ProjectileView(transform, shell, incomingMaterial, railguns, count,
                combatAudio, railShotClip, missileShotClip, missilePrefab);
            overview.BindOverview(network, sector, fleetView, ownedHulls);
            overview.ConfigureWeapons(railguns.Length, inventoryFont);
            overview.OnModulesClicked = OpenInventoryFromHud;
            overview.Configure(patrolTypes, startingDefense, startingDefense != null ? startingMob.displayName : null, inventoryFont, startingMob?.icon, spawnLayout);
            targetIndicator.transform.SetParent(transform, true);
            targetIndicator.SetActive(false);
            if (targetIndicator.TryGetComponent<LineRenderer>(out var targetRing))
            {
                targetRing.startWidth = targetRing.endWidth = 0.085f;
                targetRing.startColor = targetRing.endColor = new Color(0.35f, 0.92f, 1.0f, 0.85f);
            }
            patrolPresentation = new PatrolPresentation(transform, drone, reserveDrone, targetIndicator.transform,
                patrolCenters, explosionPrefab, patrolTypes, startingDefense, patrolShipVariants, spawnLayout);
            shipVisualCenterLocal = assembly.ComputeVisualCenter();
            rangeRing = CreateRangeRing(gunRange);
            cameras.InitializeView(position, sector.size.magnitude);
            traffic = new SectorTraffic(ship, drone, shell, incomingMaterial);
            if (startingDefense != null)
            {
                patrolPresentation.ReplaceFirst(startingMob, startingDefense != null ? startingDefense.shield : 40);
                drone = patrolPresentation.First(0);
            }
            minimap.SetPort(sector, inventoryFont);
            minimap.ConfigureCompactEveHud(inventoryFont);
            if (overview.GetComponentInParent<UnityEngine.UI.CanvasScaler>() is { } hudScaler)
            {
                hudScaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                hudScaler.referenceResolution = new Vector2(1280, 720);
                hudScaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            }
            minimap.InitializePatrolMarkers(patrolPresentation.Count);
            inventory = new CargoPanel(transform, cargoConfig, hull, goods,
                ship, railIcon, driveIcon, boosterIcon, shieldIcon, inventoryFont, authority.GeneratorSlots);
            inventory.Requested += network.Trade;
            inventory.MoveRequested += network.MoveCargo;
            dock = new DockPanel(transform, inventoryFont, goods, network, sector);
            hintsHud = new ControlHintsHud(transform, inventoryFont, OpenGameMenu, OpenInventoryFromHud);
            menu = new GameMenu(transform, inventoryFont, CloseGameMenu, OpenInventoryFromHud,
                () => StartNetwork(true), () => StartNetwork(false), () => StartNetwork(false, true),
                network.StopSession, ReturnToMainMenu, QuitGame, network);
            targetIndicator.layer = LayerMask.NameToLayer("UI");
            leadMarkers = new GameObject[count];
            for (int i = 0; i < count; i++) leadMarkers[i] = CreateLeadMarker("Lead " + i);
            SetStation(false, false);
            ready = true;
            input.SetCursorCaptured(!dedicated);
            if (pendingNetworkStart != null)
            {
                var pending = pendingNetworkStart;
                pendingNetworkStart = null;
                pending.Invoke();
            }
        }

        private DroneOrbit CreatePatrol(Transform model) =>
            new DroneOrbit(new Vector2(model.position.x, model.position.z), dronePatrol,
                dronePatrolPeriod, orbitSpeed, orbitRadii);
    }
}
