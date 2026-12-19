using UnityEngine;

namespace SpaceMMO
{
    internal sealed class FlightAuthority
    {
        internal const ulong NoPilot = ulong.MaxValue;

        private readonly Vector2 console;
        private readonly float rangeSquared;
        private DroneOrbit drone;
        private DroneOrbit reserveDrone;
        private SectorPatrols sector;
        private float safeRadius;
        public byte Patrol { get; private set; }
        public bool Protected => (Ship.Position - berth).sqrMagnitude <= safeRadius * safeRadius;
        public float SectorTime => sector.Time;
        public uint PatrolAliveMask => sector.AliveMask;
        public DroneOrbit StartingOrbit => sector.GetMob(0, 1).Orbit;

        private MobDefinition startingMob;

        public void ConfigureSector(Vector2[] positions, DefenseConfig[] types, float safe, float respawnDelay,
            DroneOrbit startOrbit = null, DefenseConfig startDefense = null, MobDefinition firstMob = null)
        {
            safeRadius = safe;
            startingMob = firstMob;
            sector = new SectorPatrols(positions, types, drone, reserveDrone, respawnDelay, startOrbit, startDefense);
            SetPatrolContacts();
        }

        private void SetPatrolContacts()
        {
            var first = sector.GetMob(Patrol, 1);
            var second = sector.GetMob(Patrol, 2);
            drone = first.Orbit;
            reserveDrone = second.Orbit;
            Combat.SetContacts(first.Defense, second.Defense, Patrol == 0 ? startingMob : null);
        }

        private void UpdateSector(float dt)
        {
            uint previouslyAlive = sector.AliveMask;
            Combat.SetProtected(Protected);
            if (Combat.Pursuing && (Ship.Position - StartingOrbit.Center).sqrMagnitude >
                startingMob.pursuitRange * startingMob.pursuitRange)
                Combat.EndPursuit();
            sector.Step(dt, startingMob, Ship.Position, Combat.Pursuing);
            byte nearest = Combat.Pursuing ? Patrol : sector.FindNearbyPatrol(Ship.Position, Patrol);
            if (nearest != Patrol)
            {
                Patrol = nearest;
                SetPatrolContacts();
                PilotTarget = 0;
                OrbitActive = false;
            }
            else
            {
                uint respawned = ((sector.AliveMask & ~previouslyAlive) >> (Patrol * 2)) & 3u;
                if (respawned != 0 && !Protected)
                    RetargetRespawned((byte)((respawned & 1u) != 0 ? 1 : 2));
            }
        }

        private void RetargetRespawned(byte target)
        {
            if (GunAutoRetarget && Combat.Target == 0)
                Combat.Target = target;
            if (PilotAutoRetarget && PilotTarget == 0)
                PilotTarget = target;

            for (int i = 0; i < DroneCombat.SlotCount; i++)
            {
                var rail = Combat.Rails[i];
                if (rail.Armed && rail.Target == 0 && rail.Retarget)
                    Combat.Assign(i, target, true);
            }
        }
        private Vector2 gunConsole;
        private PilotCommand manual;
        private float commandAge;
        private bool brakingAfterTargetLoss;

        public readonly ShipSimulation Ship;
        public ulong Pilot { get; private set; } = NoPilot;
        public ulong Gunner { get; private set; } = NoPilot;
        public DroneCombat Combat { get; private set; }
        public Vector2 DronePosition => drone.Position;
        public Vector2 ReserveDronePosition => reserveDrone.Position;
        public Vector2 DroneLead => drone.PredictPosition(Combat.FlightTime);
        public Vector2 ReserveLead => reserveDrone.PredictPosition(Combat.FlightTime);
        public const float AimAssistRadius = 0.75f;

        public void FireManual(ulong player, Vector2 aim)
        {
            if (Protected || !ControlsGun(player) || !float.IsFinite(aim.x) || !float.IsFinite(aim.y))
                return;

            Vector2 origin = Ship.Position;
            Vector2 offset = Vector2.ClampMagnitude(aim - origin, Combat.Range);
            Vector2 impact = origin + offset;
            byte target = 0;
            float best = AimAssistRadius * AimAssistRadius;
            for (byte id = 1; id <= 2; id++)
            {
                if (Combat.Health(id) == 0) continue;
                var candidate = GetDrone(id);
                Vector2 lead = candidate.PredictPosition(Combat.FlightTime);
                float error = (lead - aim).sqrMagnitude;
                if (error > best || !Combat.InRange(origin, candidate.Position))
                    continue;
                best = error;
                target = id;
                impact = lead;
            }
            Combat.Fire(origin, impact, target);
        }
        public int Respawns { get; private set; }
        public ShipCargo Cargo { get; set; }
        public int DronesDestroyed { get; private set; }
        public byte PilotTarget { get; private set; }
        public bool PilotAutoRetarget { get; private set; }
        public bool GunAutoRetarget { get; private set; }
        public bool OrbitActive { get; private set; }
        public byte OrbitPreset { get; private set; } = 1;
        public float OrbitDistance => drone.Radius(OrbitPreset);

        public FlightAuthority(ShipSimulation ship, Vector2 console, float consoleRange,
            Vector2 sectorLimit, DroneOrbit drone, DroneOrbit reserveDrone)
        {
            Ship = ship;
            this.console = console;
            rangeSquared = consoleRange * consoleRange;
            ship.SectorLimit = sectorLimit;
            this.drone = drone;
            this.reserveDrone = reserveDrone;
        }

        public ulong Captain { get; private set; } = NoPilot;
        public Vector2 CaptainConsole { private get; set; }

        public void ClaimCaptain(ulong player, Vector2 position)
        {
            if (Captain != NoPilot || Pilot == player || Gunner == player ||
                (position - CaptainConsole).sqrMagnitude > rangeSquared)
                return;
            if (Pilot != NoPilot && Gunner != NoPilot)
                return;
            Captain = player;
            if (Pilot == NoPilot)
                Pilot = player;
            else
                Gunner = player;
        }

        public void ClaimSeat(ulong player, Vector2 position)
        {
            if (Pilot == NoPilot && Gunner != player && (position - console).sqrMagnitude <= rangeSquared)
                Pilot = player;
        }

        public void SetWeapons(Vector2 station, DroneCombat combat)
        {
            gunConsole = station;
            Combat = combat;
        }

        public void ClaimGunner(ulong player, Vector2 position)
        {
            if (Combat != null && Gunner == NoPilot && Pilot != player &&
                (position - gunConsole).sqrMagnitude <= rangeSquared)
                Gunner = player;
        }

        private bool ControlsGun(ulong player) =>
            player != NoPilot && (Gunner == player || (Gunner == NoPilot && Pilot == player));

        public void SetWeaponLock(ulong player, byte target)
        {
            if (!ControlsGun(player) || !CanSelectTarget(target))
                return;
            Combat.Target = target;
            Combat.AssignWaiting(target);
        }

        public void SetAutoFire(ulong player, bool active)
        {
            if (Protected || !ControlsGun(player))
                return;
            for (int i = 0; i < DroneCombat.SlotCount; i++)
                Combat.Assign(i, Gunner == player ? Combat.Target : PilotTarget, active);
        }

        public void ToggleRail(ulong player, int index)
        {
            if (Protected || !ControlsGun(player) || index < 0 || index >= DroneCombat.SlotCount)
                return;
            byte target = Gunner == player ? Combat.Target : PilotTarget;
            var rail = Combat.Rails[index];
            Combat.Assign(index, target, !rail.Armed || (target != 0 && target != rail.Target));
        }

        public void ToggleRailRetarget(ulong player, int index)
        {
            if (ControlsGun(player) && index >= 0 && index < DroneCombat.SlotCount)
                Combat.Rails[index].Retarget = !Combat.Rails[index].Retarget;
        }

        public void SetAutoRetarget(ulong player, bool active)
        {
            if (Pilot == player)
                PilotAutoRetarget = active;
            else if (Gunner == player)
            {
                GunAutoRetarget = active;
                for (int i = 0; i < DroneCombat.SlotCount; i++)
                    Combat.Rails[i].Retarget = active;

            }
        }

        public void Release(ulong player)
        {
            if (Captain == player) Captain = NoPilot;
            if (Gunner == player)
            {
                Gunner = NoPilot;
            }
            if (Pilot != player)
                return;

            Pilot = NoPilot;
            manual = default;
        }

        public bool Docked { get; private set; }
        private Vector2 berth;
        private float dockRadius;

        public void SetPort(Vector2 position, float radius)
        {
            berth = position;
            dockRadius = radius;
        }

        public void ToggleDock(ulong player)
        {
            if (Pilot != player || Pilot == NoPilot) return;
            if (!Docked && (dockRadius <= 0 || Vector2.Distance(Ship.Position, berth) > dockRadius)) return;
            Docked = !Docked;
            OrbitActive = brakingAfterTargetLoss = false;
            manual = default;
            Ship.StopAt(Ship.Position, Ship.Heading);
        }

        public CargoConfig Yard { private get; set; }
        public ModuleState Engine { get; private set; }
        public ModuleState Booster { get; private set; }

        public int GeneratorSlots { get; set; }
        public byte SpeedOwned { get; private set; }
        public byte SpeedFitted { get; private set; }
        public byte ShieldOwned { get; private set; }
        public byte ShieldFitted { get; private set; }

        public void ChangeGenerator(ulong player, bool shield, int operation)
        {
            if (!Docked || player != Pilot || player == NoPilot) return;
            byte owned = shield ? ShieldOwned : SpeedOwned;
            byte fitted = shield ? ShieldFitted : SpeedFitted;
            if (operation == -1)
            {
                if (fitted == 0) return;
                fitted--;
            }
            else
            {
                if (SpeedFitted + ShieldFitted >= GeneratorSlots) return;
                if (operation == 1)
                {
                    if (fitted >= owned) return;
                }
                else if (operation == 2)
                {
                    if (owned >= GeneratorSlots || !Cargo.Spend(shield ? Yard.shieldGeneratorPrice : Yard.speedGeneratorPrice)) return;
                    owned++;
                }
                else return;
                fitted++;
            }

            if (shield)
            {
                ShieldOwned = owned;
                ShieldFitted = fitted;
                Combat.ShipDefense.SetShieldBonus(ShieldFitted * Yard.generatorShield);
            }
            else
            {
                SpeedOwned = owned;
                SpeedFitted = fitted;
            }
            ApplyDrive();
        }

        public void Service(ulong player, YardAction action)
        {
            if (!Docked || player != Pilot || player == NoPilot) return;
            switch (action)
            {
                case YardAction.BuyEngine when Engine == ModuleState.Unowned:
                    if (Cargo.Spend(Yard.enginePrice)) Engine = ModuleState.Installed;
                    break;
                case YardAction.BuyBooster when Booster == ModuleState.Unowned:
                    if (Cargo.Spend(Yard.boosterPrice)) Booster = ModuleState.Installed;
                    break;
                case YardAction.RemoveEngine when Engine == ModuleState.Installed:
                    Engine = ModuleState.Stored;
                    break;
                case YardAction.RemoveBooster when Booster == ModuleState.Installed:
                    Booster = ModuleState.Stored;
                    break;
                case YardAction.FitEngine when Engine == ModuleState.Stored:
                    Engine = ModuleState.Installed;
                    break;
                case YardAction.FitBooster when Booster == ModuleState.Stored:
                    Booster = ModuleState.Installed;
                    break;
                case YardAction.Repair:
                    var defense = Combat.ShipDefense;
                    if (Cargo.Spend(defense.MissingArmor * Yard.repairPerPoint)) defense.Repair();
                    return;
                default:
                    return;
            }
            ApplyDrive();
        }

        private void ApplyDrive()
        {
            float engineBonus = Engine == ModuleState.Installed ? Yard.speedBonus : 0f;
            Ship.ApplyDrive(engineBonus + SpeedFitted * Yard.generatorSpeed,
                Booster == ModuleState.Installed ? Yard.accelerationBonus : 0f);
        }

        public void BuyScrap(ulong player, int count)
        {
            if (Docked && player == Pilot && Pilot != NoPilot) Cargo.BuyScrap(count);
        }

        public void SellScrap(ulong player)
        {
            if (Docked && player == Pilot && Pilot != NoPilot) Cargo.SellScrap();
        }

        public void SetManual(ulong player, PilotCommand command)
        {
            if (Pilot != player)
                return;

            manual = command;
            commandAge = 0f;
        }

        public void SetDestination(ulong player, Vector2 destination, bool append)
        {
            if (Docked || Pilot != player || !float.IsFinite(destination.x) || !float.IsFinite(destination.y))
                return;
            if (append && Ship.WaypointCount >= ShipSimulation.MaxWaypoints) return;
            destination = Vector2.Min(Ship.SectorLimit, Vector2.Max(-Ship.SectorLimit, destination));
            OrbitActive = false;
            manual = default;
            if (append) Ship.AppendWaypoint(destination);
            else Ship.SetDestination(destination);
        }

        public void ResumeRoute(ulong player)
        {
            if (Pilot == player)
            {
                OrbitActive = false;
                Ship.ResumeRoute();
            }
        }

        public void SelectTarget(ulong player, byte target)
        {
            if (Pilot != player || !CanSelectTarget(target))
                return;
            PilotTarget = target;
            if (ControlsGun(player))
                Combat.AssignWaiting(target);
            if (target == 0)
                OrbitActive = false;
        }

        public void SetOrbit(ulong player, bool active)
        {
            if (Docked || Pilot != player || PilotTarget == 0)
                return;
            OrbitActive = active;
            if (active)
                Ship.PauseRoute();
        }

        public void SetOrbitPreset(ulong player, byte preset)
        {
            if (Pilot != player || preset >= 3)
                return;

            OrbitPreset = preset;
            SetOrbit(player, true);
        }

        public void Step(float deltaTime)
        {
            commandAge += deltaTime;
            PilotCommand command = commandAge < 0.3f ? manual : default;
            if (Pilot != NoPilot && command.IsActive)
            {
                OrbitActive = false;
                brakingAfterTargetLoss = false;
            }

            UpdateSector(deltaTime);
            if (Combat != null)
            {
                Combat.Step(deltaTime, Ship.Position, Ship.Heading, drone, reserveDrone);
                for (byte destroyed = 1; destroyed <= 2; destroyed++)
                {
                    if (!sector.ScheduleRespawn(Patrol, destroyed))
                        continue;
                    Combat.ReplaceTarget(destroyed);
                    DronesDestroyed++;
                    Cargo?.Collect(Patrol == 0 && destroyed == 1 && startingMob != null ? startingMob.credits : null);
                    byte other = (byte)(3 - destroyed);
                    byte next = Combat.Health(other) > 0 ? other : (byte)0;
                    if (Combat.Target == destroyed)
                        Combat.Target = GunAutoRetarget ? next : (byte)0;
                    if (PilotTarget == destroyed)
                    {
                        PilotTarget = PilotAutoRetarget ? next : (byte)0;
                        if (PilotTarget == 0)
                        {
                            brakingAfterTargetLoss = OrbitActive;
                            OrbitActive = false;
                        }
                    }
                }
            }
            if (Combat != null && Combat.ShipDefense.Armor == 0)
            {
                Docked = false;
                Ship.Respawn();
                Combat.ResetShip();
                manual = default;
                PilotTarget = 0;
                OrbitActive = brakingAfterTargetLoss = false;
                Respawns++;
                return;
            }
            if (Docked) return;
            Vector2? orbitVelocity = OrbitActive ? GetDrone(PilotTarget).Steer(Ship.Position, OrbitDistance) : (Vector2?)null;
            if (OrbitActive || Ship.RouteActive || Ship.Speed <= 0f)
                brakingAfterTargetLoss = false;
            Ship.Step(command, Pilot != NoPilot && !brakingAfterTargetLoss, deltaTime, orbitVelocity);
            Combat.SetProtected(Protected);
        }

        private bool CanSelectTarget(byte target) =>
            target == 0 || (target <= 2 && Combat.Health(target) > 0);

        private DroneOrbit GetDrone(byte target) => target == 2 ? reserveDrone : drone;
    }

    internal enum ModuleState : byte { Unowned, Stored, Installed }
    internal enum YardAction : byte { BuyEngine, BuyBooster, RemoveEngine, RemoveBooster, FitEngine, FitBooster, Repair }

    internal struct FlightSnapshot
    {
        public Vector2 Position;
        public float Heading;
        public float Pitch;
        public float Bank;
        public Vector2 Destination;
        public Vector2[] Waypoints;
        public int WaypointCount;
        public bool HasDestination;
        public bool Docked;
        public bool RouteActive;
        public ulong Pilot;
        public Vector2 DronePosition;
        public Vector2 ReserveDronePosition;
        public Vector2 DroneLead;
        public Vector2 ReserveLead;
        public byte Patrol;
        public float SectorTime;
        public uint PatrolAliveMask;
        public Vector2 StartingPosition;
        public float StartingHeading;
        public bool Protected;
        public int DronesDestroyed;
        public int Credits, Gold, Scrap;
        public byte[] CargoSlots;
        public byte PilotTarget;
        public bool PilotAutoRetarget;
        public bool GunAutoRetarget;
        public bool OrbitActive;
        public byte OrbitPreset;
        public float OrbitDistance;
        public ulong Gunner;
        public ulong Captain;
        public int DroneHealth;
        public int DroneShield;
        public int ReserveDroneShield;
        public int ShipShield, MaxShipShield;
        public byte SpeedOwned, SpeedFitted, ShieldOwned, ShieldFitted;
        public int ShipArmor;
        public ModuleState Engine, Booster;
        public int Respawns;
        public int ReserveDroneHealth;
        public byte WeaponTarget;
        public bool AutoFire;
        public RailState[] Rails;
        public int ShotId;
        public float ShotAge;
        public float ShotFlightTime;
        public Vector2 ShotOrigin;
        public Vector2 ShotEnd;
    }
}
