using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class FlightAuthority
    {
        internal const ulong NoPilot = ulong.MaxValue;

        private readonly Vector2 console;
        private readonly float rangeSquared;
        private DroneOrbit drone;
        private DroneOrbit reserveDrone;
        private SectorPatrols sector;
        private readonly SectorIdentity ids;
        public SectorPatrols Sector => sector;
        internal SectorDefinition Layout => layout;
        internal SectorIdentity Ids => ids;
        public byte HullIndex { get; set; }
        public uint ShipId { get; private set; }
        public uint HostPlayerId { get; }
        public uint CreatePlayerId() => ids.Allocate();
        public SectorContacts Contacts => new(sector.States);
        public float SensorRange { get; private set; }
        private readonly FlightAuthority[] solo = new FlightAuthority[1];
        private SectorDefinition layout;
        private SpaceBody[] bodies = System.Array.Empty<SpaceBody>();
        public bool Protected => Docked || layout.Safe(Ship.Position);
        public float SectorTime => sector.Time;
        private MobDefinition startingMob;

        public void ConfigureSector(Vector2[] positions, DefenseConfig[] types, SectorDefinition definition, float respawnDelay,
            float sensorRange, MobMotion motion, DroneOrbit startOrbit = null, DefenseConfig startDefense = null, MobDefinition firstMob = null,
            MobDefinition[] patrolMobs = null, SpawnLayout layoutData = null)
        {
            layout = definition;
            startingMob = firstMob;
            sector = new SectorPatrols(ids, positions, types, drone, reserveDrone, respawnDelay, startOrbit, startDefense, firstMob, motion, Combat.EnemyGun, Combat.AlertRange, patrolMobs, layoutData, definition ? definition.size * .5f : default);
            sector.SetBodies(bodies);
            SensorRange = sensorRange;
            Combat.Bind(sector, ShipId, firstMob);
            sector.Capture(Combat.FlightTime);
        }

        internal void JoinSector(SectorInstance destination)
        {
            sector = destination.Patrols;
            startingMob = destination.First;
            SensorRange = destination.SensorRange;
            layout = destination.Layout;
            bodies = destination.Bodies;
            Combat.Bind(sector, ShipId, startingMob);
            sector.FlushIdle();
            sector.Capture(Combat.FlightTime);
        }

        internal bool TryTransfer(ulong player, SectorRegistry registry)
        {
            if (player == NoPilot || Pilot != player || Docked || Combat.ShipDefense.Armor <= 0)
                return false;

            var gate = layout.GateAt(Ship.Position);
            if (gate == null || gate.destinationSector == layout ||
                !layout.TryGetArrival(gate, out var position, out var heading))
                return false;
            var destination = registry.Get(gate.destinationSector);
            if (destination == null) return false;
            Relocate(destination,position,heading);
            return true;
        }

        internal void Relocate(SectorInstance destination, Vector2 position, float heading)
        {
            JoinSector(destination);
            Ship.SectorLimit = layout.size * .5f;
            Ship.SetRespawnPoint(position, heading);
            Ship.StopAt(position, heading);
            PilotTarget = 0;
            OrbitActive = false;
            brakingAfterTargetLoss = false;
            manual = default;
            Combat.SetProtected(Protected);
        }

        /// <summary>Регистрирует космические тела сектора для столкновений и гравитации.</summary>
        public void SetBodies(SpaceBody[] spaceBodies)
        {
            bodies = spaceBodies ?? System.Array.Empty<SpaceBody>();
            sector?.SetBodies(bodies);
        }

        public void StepFleet(float dt, System.Collections.Generic.IReadOnlyList<FlightAuthority> fleet)
        {
            for (int i = 0; i < fleet.Count; i++) fleet[i].Combat.Players = fleet;
            sector.Step(dt, fleet);
            for (int i = 0; i < fleet.Count; i++) fleet[i].StepShip(dt);
            sector.Capture(Combat.FlightTime);
        }

        private uint Nearest(bool allowBeyondSensors = false)
        {
            float sensorSq = SensorRange * SensorRange;
            float bestInSensor = sensorSq;
            float bestAny = float.PositiveInfinity;
            uint resultInSensor = 0;
            uint resultAny = 0;
            for (int i = 0; i < sector.Count; i++)
            {
                var mob = sector[i];
                if (mob.Defense.Armor <= 0) continue;
                float distance = (mob.Orbit.Position - Ship.Position).sqrMagnitude;
                if (distance <= bestInSensor)
                {
                    bestInSensor = distance;
                    resultInSensor = mob.Id;
                }
                if (allowBeyondSensors && distance < bestAny)
                {
                    bestAny = distance;
                    resultAny = mob.Id;
                }
            }
            return resultInSensor != 0 ? resultInSensor : resultAny;
        }

        internal bool Tracks(uint id)
        {
            if (id == 0) return false;
            if (PilotTarget == id || Combat.Target == id) return true;
            for (int i = 0; i < Combat.SlotCount; i++)
                if (Combat.Rails[i].Target == id) return true;
            return false;
        }

        private bool Lost(uint id) => id != 0 && !sector.TryGetLiving(id, out _) && Combat.FindPlayer(id) == null;

        private void UpdateSector(float dt)
        {
            Combat.SetProtected(Protected);
            bool lostPilot = Lost(PilotTarget);
            bool lostGun = Lost(Combat.Target);
            if (lostPilot) PilotTarget = 0;
            if (lostGun) Combat.Target = 0;
            bool autoFire = Combat.AutoFire;
            bool needTarget = (PilotAutoRetarget && PilotTarget == 0) || (GunAutoRetarget && Combat.Target == 0)
                || (autoFire && (PilotTarget == 0 || Combat.Target == 0));
            for (int i = 0; i < Combat.SlotCount; i++)
            {
                ref var rail = ref Combat.Rails[i];
                if (Lost(rail.Target))
                {
                    rail.Target = 0;
                    if (!rail.Retarget) rail.Armed = false;
                }
                needTarget |= rail.Armed && (rail.Retarget || autoFire) && rail.Target == 0;
            }
            if ((!Protected || autoFire) && needTarget)
                AssignNearestWaiting(Nearest(autoFire));
            if (lostPilot && PilotTarget == 0 && navigation == NavigationTarget.None) StopOrbit();
        }

        private void StopOrbit()
        {
            brakingAfterTargetLoss = OrbitActive;
            OrbitActive = false;
        }

        private void AssignNearestWaiting(uint target)
        {
            if (target == 0) return;
            if (Combat.Target == 0 && (GunAutoRetarget || Combat.AutoFire))
                Combat.Target = target;
            if (PilotTarget == 0 && (PilotAutoRetarget || Combat.AutoFire))
                PilotTarget = target;

            for (int i = 0; i < Combat.SlotCount; i++)
            {
                var rail = Combat.Rails[i];
                if (rail.Armed && rail.Target == 0 && (rail.Retarget || Combat.AutoFire))
                    Combat.Assign(i, target, true);
            }
        }
        internal Vector2 GunConsole => gunConsole;
        private Vector2 gunConsole;
        private PilotCommand manual;
        private float commandAge;
        private float pilotAvoidSide;
        private bool brakingAfterTargetLoss;

        public readonly ShipSimulation Ship;
        public ulong Pilot { get; private set; } = NoPilot;
        public ulong Gunner { get; private set; } = NoPilot;
        public DroneCombat Combat { get; private set; }
        public const float AimAssistRadius = 1.15f;

        public void FireManual(ulong player, Vector2 aim, float aimY = 0f)
        {
            if (Protected || !ControlsGun(player) || !float.IsFinite(aim.x) || !float.IsFinite(aim.y))
                return;

            Vector2 origin = Ship.Position;
            Vector2 offset = Vector2.ClampMagnitude(aim - origin, Combat.Range);
            Vector2 impact = origin + offset;
            float impactY = float.IsFinite(aimY) ? Mathf.Clamp(aimY, -25f, 25f) : 0f;
            uint target = 0;
            float maxErrSq = AimAssistRadius * AimAssistRadius;
            float best = maxErrSq;
            Vector3 aim3D = new Vector3(impact.x, impactY, impact.y);
            for (int i = 0; i < sector.Count; i++)
            {
                var mob = sector[i];
                if (mob.Defense.Armor <= 0) continue;
                var candidate = mob.Orbit;
                if (!Combat.InRange(origin, candidate.Position)) continue;

                Vector3 bodyPos = new Vector3(candidate.Position.x, candidate.Altitude, candidate.Position.y);
                Vector2 lead = candidate.PredictPosition(Combat.FlightTime);
                Vector3 leadPos = new Vector3(lead.x, candidate.Altitude, lead.y);

                float bodyErrSq = (bodyPos - aim3D).sqrMagnitude;
                float leadErrSq = (leadPos - aim3D).sqrMagnitude;
                float errSq = Mathf.Min(bodyErrSq, leadErrSq);
                if (errSq > best) continue;

                best = errSq;
                target = mob.Id;
            }
            if (Combat.Players != null)
                foreach (var other in Combat.Players)
                {
                    if (other == this || other.Protected || other.Layout != Layout || !Combat.InRange(origin, other.Ship.Position)) continue;
                    Vector2 lead = other.Ship.Position + other.Ship.Velocity * Combat.FlightTime;
                    float error = (lead - impact).sqrMagnitude + Mathf.Pow(other.Ship.Altitude - impactY, 2);
                    if (error >= best) continue;
                    best = error;
                    target = other.ShipId;
                }
            Combat.Fire(origin, impact, target, impactY);
        }
        public int Respawns { get; private set; }
        public ShipCargo Cargo { get; set; }
        public int DronesDestroyed { get; private set; }
        public uint PilotTarget { get; private set; }
        public bool PilotAutoRetarget { get; private set; }
        public bool GunAutoRetarget { get; private set; }
        private bool orbitActive;
        public bool OrbitActive
        {
            get => orbitActive;
            private set
            {
                orbitActive = value;
                navigation = NavigationTarget.None;
                followedShip = null;
            }
        }
        public byte OrbitPreset { get; private set; } = 1;
        public float OrbitDistance => drone.Radius(OrbitPreset);

        public FlightAuthority(ShipSimulation ship, Vector2 console, float consoleRange,
            Vector2 sectorLimit, DroneOrbit drone, DroneOrbit reserveDrone, FlightAuthority world = null)
        {
            Ship = ship;
            ids = world?.ids ?? new SectorIdentity();
            solo[0] = this;
            ShipId = ids.Allocate();
            HostPlayerId = CreatePlayerId();
            this.console = console;
            rangeSquared = consoleRange * consoleRange;
            ship.SectorLimit = sectorLimit;
            this.drone = drone;
            this.reserveDrone = reserveDrone;
        }

        public ulong Captain { get; private set; } = NoPilot;
        public Vector2 CaptainConsole { get; set; }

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
            if (Combat != null) Combat.Destroyed -= RewardKill;
            Combat = combat;
            Combat.Destroyed += RewardKill;
        }

        public void ClaimGunner(ulong player, Vector2 position)
        {
            if (Combat != null && Gunner == NoPilot && Pilot != player &&
                (position - gunConsole).sqrMagnitude <= rangeSquared)
                Gunner = player;
        }

        private bool ControlsGun(ulong player) =>
            player != NoPilot && (Gunner == player || (Gunner == NoPilot && Pilot == player));

        public void SetWeaponLock(ulong player, uint target)
        {
            if (!ControlsGun(player) || !CanSelectTarget(target))
                return;
            Combat.Target = target;
            Combat.AssignWaiting(target);
        }

        public void SetAutoFire(ulong player, bool active)
        {
            if (Docked || !ControlsGun(player))
                return;
            uint target = Gunner == player ? Combat.Target : PilotTarget;
            if (active && (target == 0 || !sector.TryGetLiving(target, out _)))
                target = Nearest(true);
            if (active && target != 0)
            {
                if (Pilot == player && (PilotTarget == 0 || !sector.TryGetLiving(PilotTarget, out _)))
                    PilotTarget = target;
                if (Combat.Target == 0 || !sector.TryGetLiving(Combat.Target, out _))
                    Combat.Target = target;
            }

            for (int i = 0; i < Combat.SlotCount; i++)
                Combat.Assign(i, target, active);
        }

        public void FireAtPlayer(ulong player, uint id, int slot)
        {
            if (!ControlsGun(player) || Protected || slot < -1 || slot >= Combat.SlotCount) return;
            var opponent = Combat.FindPlayer(id);
            if (opponent == null || opponent.Protected || !InOverview(opponent.Ship.Position)) return;
            for (int i = 0; i < Combat.SlotCount; i++)
            {
                if (slot >= 0 && slot != i) continue;
                var rail = Combat.Rails[i];
                Combat.Assign(i, id, slot < 0 || !rail.Armed || rail.Target != id);
            }
        }

        public void ToggleRail(ulong player, int index)
        {
            if (Protected || !ControlsGun(player) || index < 0 || index >= Combat.SlotCount)
                return;
            uint target = Gunner == player ? Combat.Target : PilotTarget;
            var rail = Combat.Rails[index];
            Combat.Assign(index, target, !rail.Armed || (target != 0 && target != rail.Target));
        }

        public void ToggleRailRetarget(ulong player, int index)
        {
            if (ControlsGun(player) && index >= 0 && index < Combat.SlotCount)
                Combat.Rails[index].Retarget = !Combat.Rails[index].Retarget;
        }

        public void SetAutoRetarget(ulong player, bool active)
        {
            if (Pilot == player)
                PilotAutoRetarget = active;
            else if (Gunner == player)
            {
                GunAutoRetarget = active;
                for (int i = 0; i < Combat.SlotCount; i++)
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

        public void ToggleDock(ulong player)
        {
            if (Pilot != player || Pilot == NoPilot) return;
            if (!Docked && layout.StationAt(Ship.Position) == null) return;
            Docked = !Docked;
            OrbitActive = brakingAfterTargetLoss = false;
            manual = default;
            Ship.StopAt(Ship.Position, Ship.Heading);
        }

        public CargoConfig Yard { get; set; }
        public ModuleState Engine { get; private set; }
        public ModuleState Booster { get; private set; }

        public int GeneratorSlots { get; set; }
        public byte SpeedFitted { get; private set; }
        public byte ShieldFitted { get; private set; }

        private void ApplyDrive()
        {
            float engineBonus = Engine == ModuleState.Installed ? Yard.speedBonus : 0f;
            Ship.ApplyDrive(engineBonus + SpeedFitted * Yard.generatorSpeed,
                Booster == ModuleState.Installed ? Yard.accelerationBonus : 0f);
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

        public void SelectTarget(ulong player, uint target)
        {
            if (Pilot != player || !CanSelectTarget(target))
                return;
            PilotTarget = target;
            if (ControlsGun(player))
            {
                if (target != 0 && Combat.AutoFire)
                {
                    Combat.Target = target;
                    for (int i = 0; i < Combat.SlotCount; i++)
                        if (Combat.Rails[i].Armed)
                            Combat.Assign(i, target, true);
                }
                else
                {
                    Combat.AssignWaiting(target);
                }
            }
            if (target == 0)
                OrbitActive = false;
        }

        public void SetOrbit(ulong player, bool active)
        {
            if (Docked || Pilot != player || (active && PilotTarget == 0))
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

        public void Step(float deltaTime) => StepFleet(deltaTime, solo);

        private void RewardKill(SectorPatrols.Mob victim)
        {
            uint deadId = victim.Id;
            bool autoFire = Combat != null && Combat.AutoFire;
            uint next = Nearest(autoFire);
            Combat.ReplaceTarget(deadId, next);
            DronesDestroyed++;
            Cargo?.Collect(victim.Wave != null ? victim.Definition : victim == sector[0] ? startingMob : null);
            if (Combat.Target == deadId) Combat.Target = (GunAutoRetarget || autoFire) ? next : 0;
            if (PilotTarget != deadId) return;
            PilotTarget = (PilotAutoRetarget || autoFire) ? next : 0;
            if (PilotTarget == 0 && navigation == NavigationTarget.None) StopOrbit();
        }

        private void StepShip(float deltaTime)
        {
            commandAge += deltaTime;
            PilotCommand command = commandAge < 0.3f ? manual : default;
            if (Pilot != NoPilot && command.BreaksAutopilot)
            {
                OrbitActive = false;
                brakingAfterTargetLoss = false;
            }

            UpdateSector(deltaTime);
            if (Combat != null)
            {
                Combat.Step(deltaTime, Ship.Position, Ship.Heading);
            }
            if (Combat != null && Combat.ShipDefense.Armor == 0)
            {
                Docked = false;
                Ship.Respawn();
                ShipId = ids.Allocate();
                Combat.ShipId = ShipId;
                Combat.ResetShip();
                manual = default;
                PilotTarget = 0;
                OrbitActive = brakingAfterTargetLoss = false;
                Respawns++;
                return;
            }
            if (Docked || Pilot == NoPilot) OrbitActive = false;
            if (Docked) return;
            Vector2? orbitVelocity = null;
            if (navigation != NavigationTarget.None)
                orbitVelocity = NavigateToContact();
            else if (OrbitActive && sector.TryGetLiving(PilotTarget, out var tracked))
            {
                Vector2 toOrbit = tracked.Orbit.Position - Ship.Position;
                orbitVelocity = toOrbit.sqrMagnitude > OrbitDistance * OrbitDistance * 1.55f
                    ? toOrbit.normalized * Ship.MaxSpeed
                    : tracked.Orbit.Steer(Ship.Position, OrbitDistance);
            }
            if (orbitVelocity.HasValue && orbitVelocity.Value.sqrMagnitude > 0.001f)
            {
                Vector2 steered = SpaceBody.SteerAroundObstacles(Ship.Position, orbitVelocity.Value, Ship.Speed, 1.35f, bodies, ref pilotAvoidSide);
                orbitVelocity = steered * orbitVelocity.Value.magnitude;
            }
            Vector2? routeSteerDir = null;
            if (!orbitVelocity.HasValue && Ship.RouteActive && Ship.Destination.HasValue)
            {
                Vector2 rawOffset = Ship.Destination.Value - Ship.Position;
                if (rawOffset.sqrMagnitude > 0.01f)
                    routeSteerDir = SpaceBody.SteerAroundObstacles(Ship.Position, rawOffset, Ship.Speed, 1.35f, bodies, ref pilotAvoidSide);
            }
            else if (!orbitVelocity.HasValue)
            {
                pilotAvoidSide = 0f;
            }
            Vector2 gravity = GravityPull();
            Ship.AddGravity(gravity);
            if (OrbitActive || Ship.RouteActive || Ship.Speed <= 0f)
                brakingAfterTargetLoss = false;
            Ship.Step(command, Pilot != NoPilot && !brakingAfterTargetLoss, deltaTime, orbitVelocity, routeSteerDir);
            ResolveBodies();
            Combat.SetProtected(Protected);
        }

        private Vector2 GravityPull()
        {
            Vector2 pull = Vector2.zero;
            for (int i = 0; i < bodies.Length; i++)
            {
                var accel = bodies[i].GravityAt(Ship.Position);
                if (accel.HasValue) pull += accel.Value;
            }
            return pull;
        }

        /// <summary>
        /// Столкновения с телами сектора. Твёрдые тела отталкивают корабль к поверхности,
        /// слои фона («грубина») пропускают его насквозь.
        /// </summary>
        private void ResolveBodies()
        {
            bool keepRoute = Ship.RouteActive && !manual.IsActive;
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                if (!body.IsSolid) continue;
                if (body.TryResolveCollision(Ship.Position, Ship.Altitude, 1.2f, out var resolvedPos, out var normal))
                    Ship.Collide(resolvedPos, normal, body.Restitution, !keepRoute);
            }
        }

        private bool CanSelectTarget(uint target) => target == 0 || sector.TryGetLiving(target, out _);
    }

    internal enum ModuleState : byte { Unowned, Installed }
    internal struct FlightSnapshot
    {
        public Vector2 Position;
        public float Altitude;
        public float Speed;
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
        public float SectorTime, SensorRange;
        public bool Protected;
        public int DronesDestroyed;
        public int Credits, Gold, CargoUsed;
        public byte[] CargoSlots;
        public ushort[] Items, Weapons;
        public bool[] Owned;
        public int Experience, Missed, Revision;
        public Receipt Result;
        public uint ShipId, HostPlayerId, GuestPlayerId;
        public SectorContacts Contacts;
        public uint PilotTargetId, WeaponTargetId;
        public int PilotTarget => Contacts.Row(PilotTargetId);
        public bool PilotAutoRetarget;
        public bool GunAutoRetarget;
        public bool OrbitActive;
        public byte OrbitPreset;
        public float OrbitDistance;
        public ulong Gunner;
        public ulong Captain;
        public int ShipShield, MaxShipShield;
        public byte SpeedFitted, ShieldFitted;
        public int ShipArmor;
        public ModuleState Engine, Booster;
        public int Respawns;
        public int WeaponTarget => Contacts.Row(WeaponTargetId);
        public bool AutoFire;
        public RailState[] Rails;
        public int ShotId;
        public float ShotAge;
        public float ShotFlightTime;
        public Vector2 ShotOrigin;
        public Vector2 ShotEnd;
        public float ShotEndY;
    }
}
