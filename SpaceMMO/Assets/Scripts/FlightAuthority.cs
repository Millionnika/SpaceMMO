using UnityEngine;

namespace SpaceMMO
{
    internal sealed class FlightAuthority
    {
        internal const ulong NoPilot = ulong.MaxValue;

        private readonly Vector2 console;
        private readonly float rangeSquared;
        private readonly float sectorHalfExtent;
        private readonly DroneOrbit drone;
        private readonly DroneOrbit reserveDrone;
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
            if (!ControlsGun(player) || !float.IsFinite(aim.x) || !float.IsFinite(aim.y))
                return;

            Vector2 origin = Ship.Position;
            Vector2 offset = Vector2.ClampMagnitude(aim - origin, Combat.Range);
            Vector2 impact = origin + offset;
            byte target = 0;
            float best = AimAssistRadius * AimAssistRadius;
            for (byte id = 1; id <= 2; id++)
            {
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
            float sectorHalfExtent, DroneOrbit drone, DroneOrbit reserveDrone)
        {
            Ship = ship;
            this.console = console;
            rangeSquared = consoleRange * consoleRange;
            this.sectorHalfExtent = sectorHalfExtent;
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
            SelectCaptainTab(player, Pilot != NoPilot);
        }

        public void SelectCaptainTab(ulong player, bool weapons)
        {
            if (player == NoPilot || Captain != player)
                return;
            ulong owner = weapons ? Gunner : Pilot;
            if (owner != NoPilot)
                return;
            if (weapons)
            {
                if (Pilot == player)
                {
                    Pilot = NoPilot;
                    manual = default;
                }
                Gunner = player;
            }
            else
            {
                if (Gunner == player) Gunner = NoPilot;
                Pilot = player;
            }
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
            if (!ControlsGun(player) || target > 2)
                return;
            Combat.Target = target;
            Combat.AssignWaiting(target);
        }

        public void SetAutoFire(ulong player, bool active)
        {
            if (!ControlsGun(player))
                return;
            for (int i = 0; i < DroneCombat.SlotCount; i++)
                Combat.Assign(i, Gunner == player ? Combat.Target : PilotTarget, active);
        }

        public void ToggleRail(ulong player, int index)
        {
            if (!ControlsGun(player) || index < 0 || index >= DroneCombat.SlotCount)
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

        public void SetDestination(ulong player, Vector2 destination)
        {
            Vector2 offset = destination - Ship.Position;
            if (!Docked && Pilot == player && Mathf.Abs(offset.x) <= sectorHalfExtent + 2f &&
                Mathf.Abs(offset.y) <= sectorHalfExtent + 2f)
            {
                OrbitActive = false;
                Ship.SetDestination(destination);
            }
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
            if (Pilot != player || target > 2)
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

            drone.Step(deltaTime);
            reserveDrone.Step(deltaTime);
            if (Combat != null)
            {
                Combat.Step(deltaTime, Ship.Position, Ship.Heading, drone, reserveDrone);
                for (byte destroyed = 1; destroyed <= 2; destroyed++)
                {
                    if (Combat.Health(destroyed) != 0)
                        continue;
                    Combat.ReplaceTarget(destroyed);
                    DronesDestroyed++;
                    Cargo?.Collect();
                    GetDrone(destroyed).RestartPatrol();
                    Combat.RestoreTarget(destroyed);
                    byte next = (byte)(3 - destroyed);
                    if (Combat.Target == destroyed)
                        Combat.Target = GunAutoRetarget ? next : (byte)0;
                    if (PilotTarget == destroyed)
                    {
                        PilotTarget = PilotAutoRetarget ? next : (byte)0;
                        if (!PilotAutoRetarget)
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
        }

        private DroneOrbit GetDrone(byte target) => target == 2 ? reserveDrone : drone;
    }

    internal struct FlightSnapshot
    {
        public Vector2 Position;
        public float Heading;
        public float Pitch;
        public float Bank;
        public Vector2 Destination;
        public bool HasDestination;
        public bool Docked;
        public bool RouteActive;
        public ulong Pilot;
        public Vector2 DronePosition;
        public Vector2 ReserveDronePosition;
        public Vector2 DroneLead;
        public Vector2 ReserveLead;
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
        public int ShipShield;
        public int ShipArmor;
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
