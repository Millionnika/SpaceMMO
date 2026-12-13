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
        private byte pendingWeaponTarget;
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
            if (!ControlsGun(player) || Combat.AutoFire || !float.IsFinite(aim.x) || !float.IsFinite(aim.y))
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
            pendingWeaponTarget = 0;
            if (target == 0)
                Combat.AutoFire = false;
        }

        public void SetAutoFire(ulong player, bool active)
        {
            if (ControlsGun(player))
                Combat.AutoFire = active;
        }

        public void SetAutoRetarget(ulong player, bool active)
        {
            if (Pilot == player)
                PilotAutoRetarget = active;
            else if (Gunner == player)
            {
                GunAutoRetarget = active;
                if (!active)
                    pendingWeaponTarget = 0;
            }
        }

        public void Release(ulong player)
        {
            if (Gunner == player)
            {
                Gunner = NoPilot;
            }
            if (Pilot != player)
                return;

            Pilot = NoPilot;
            manual = default;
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
            if (Pilot == player && Mathf.Abs(destination.x) <= sectorHalfExtent &&
                Mathf.Abs(destination.y) <= sectorHalfExtent)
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
            if (target == 0)
                OrbitActive = false;
        }

        public void SetOrbit(ulong player, bool active)
        {
            if (Pilot != player || PilotTarget == 0)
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
            if (Pilot != NoPilot && (command.Throttle != 0f || command.Turn != 0f))
            {
                OrbitActive = false;
                brakingAfterTargetLoss = false;
            }

            drone.Step(deltaTime);
            reserveDrone.Step(deltaTime);
            if (Combat != null)
            {
                if (pendingWeaponTarget != 0 && Combat.InRange(Ship.Position, GetDrone(pendingWeaponTarget).Position))
                {
                    Combat.Target = pendingWeaponTarget;
                    pendingWeaponTarget = 0;
                }
                var target = GetDrone(Combat.Target);
                byte destroyed = Combat.Step(deltaTime, Ship.Position,
                    target.Position, target.PredictPosition(Combat.FlightTime));
                if (destroyed != 0)
                {
                    DronesDestroyed++;
                    GetDrone(destroyed).RestartPatrol();
                    Combat.RestoreTarget(destroyed);
                    byte next = (byte)(3 - destroyed);
                    if (Combat.Target == destroyed)
                    {
                        Combat.Target = 0;
                        pendingWeaponTarget = GunAutoRetarget ? next : (byte)0;
                    }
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
        public Vector2 Destination;
        public bool HasDestination;
        public bool RouteActive;
        public ulong Pilot;
        public Vector2 DronePosition;
        public Vector2 ReserveDronePosition;
        public Vector2 DroneLead;
        public Vector2 ReserveLead;
        public int DronesDestroyed;
        public byte PilotTarget;
        public bool PilotAutoRetarget;
        public bool GunAutoRetarget;
        public bool OrbitActive;
        public byte OrbitPreset;
        public float OrbitDistance;
        public ulong Gunner;
        public int DroneHealth;
        public int ReserveDroneHealth;
        public byte WeaponTarget;
        public bool AutoFire;
        public int ShotId;
        public float ShotAge;
        public float ShotFlightTime;
        public Vector2 ShotOrigin;
        public Vector2 ShotEnd;
    }
}
