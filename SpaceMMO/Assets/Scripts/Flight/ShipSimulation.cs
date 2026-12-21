using UnityEngine;

namespace SpaceMMO
{
    public readonly struct PilotCommand
    {
        public readonly float Throttle;
        public readonly float Turn;
        public readonly float Strafe;
        public readonly float Pitch;
        public bool IsActive => Throttle != 0f || Turn != 0f || Strafe != 0f || Pitch != 0f;

        public PilotCommand(float throttle, float turn, float strafe, float pitch)
        {
            Throttle = Mathf.Clamp(throttle, -1f, 1f);
            Turn = Mathf.Clamp(turn, -1f, 1f);
            Strafe = Mathf.Clamp(strafe, -1f, 1f);
            Pitch = Mathf.Clamp(pitch, -1f, 1f);
        }
    }

    public sealed class ShipSimulation
    {
        private readonly float baseSpeed, baseAcceleration;
        private float maxSpeed;
        private float acceleration;
        private readonly float braking;
        private readonly float turnRate;
        private readonly float arrivalRadius;
        private readonly Vector2 spawn;
        private readonly float spawnHeading;

        public Vector2 Position { get; private set; }
        public float Altitude { get; private set; }
        public float Heading { get; private set; }
        public const float AltitudeLimit = 2.5f;
        private readonly float maxPitch;
        private readonly float maxBank;
        private Vector2 localVelocity;
        public float Speed => localVelocity.magnitude;
        public float Pitch { get; private set; }
        public float Bank { get; private set; }
        public const int MaxWaypoints = 16;
        private const float RouteSpeedInTightTurn = .65f;
        private const float RouteTurnRadiusMargin = .75f;
        internal readonly Vector2[] Waypoints = new Vector2[MaxWaypoints];
        public int WaypointCount { get; private set; }
        public Vector2? Destination => WaypointCount > 0 ? Waypoints[0] : (Vector2?)null;
        internal Vector2 SectorLimit { get; set; } = Vector2.positiveInfinity;
        public bool RouteActive { get; private set; }

        // Инерция: 0 = мгновенная остановка, 1 = базовое торможение корпуса (выше инерция).
        [Range(0f, 1f)] public float Inertia { get; set; } = .34f;
        // Сила гравитации от тел, суммируется по всем телам в зоне.
        private Vector2 gravityAccum;

        public ShipSimulation(Vector2 position, float heading, float maxSpeed,
            float acceleration, float braking, float turnRate, float arrivalRadius, float maxPitch = 45f, float maxBank = 12f)
        {
            Position = spawn = position;
            Heading = spawnHeading = heading;
            this.maxSpeed = baseSpeed = maxSpeed;
            this.acceleration = baseAcceleration = acceleration;
            this.braking = braking;
            this.turnRate = turnRate;
            this.arrivalRadius = arrivalRadius;
            this.maxPitch = maxPitch;
            this.maxBank = maxBank;
        }

        internal void ApplyDrive(float speedBonus, float accelerationBonus)
        {
            maxSpeed = baseSpeed + speedBonus;
            acceleration = baseAcceleration + accelerationBonus;
        }

        public void Respawn()
        {
            StopAt(spawn, spawnHeading);
        }

        internal void StopAt(Vector2 position, float heading)
        {
            Position = position;
            Altitude = 0f;
            Heading = heading;
            localVelocity = Vector2.zero;
            gravityAccum = Vector2.zero;
            Pitch = Bank = 0f;
            CancelRoute();
        }

        /// <summary>Выталкивает корабль на поверхность тела и гасит/отражает нормальную скорость.</summary>
        internal void Collide(Vector2 surfacePosition, Vector2 normal, float restitution, bool cancelRoute = true)
        {
            Position = surfacePosition;
            if (cancelRoute) CancelRoute();
            float radians = Heading * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            var right = new Vector2(forward.y, -forward.x);
            Vector2 worldVelocity = right * localVelocity.x + forward * localVelocity.y;
            float inward = Vector2.Dot(worldVelocity, normal);
            if (inward < 0f)
            {
                worldVelocity -= normal * (inward * (1f + Mathf.Clamp01(restitution)));
                localVelocity = new Vector2(Vector2.Dot(worldVelocity, right), Vector2.Dot(worldVelocity, forward));
            }
        }

        public void SetDestination(Vector2 destination)
        {
            WaypointCount = 0;
            AppendWaypoint(destination);
        }

        public void AppendWaypoint(Vector2 destination)
        {
            if (WaypointCount >= MaxWaypoints) return;
            Waypoints[WaypointCount++] = destination;
            ResumeRoute();
        }

        public void ResumeRoute() => RouteActive = Destination.HasValue;

        public void PauseRoute() => RouteActive = false;

        private void CancelRoute()
        {
            WaypointCount = 0;
            PauseRoute();
        }

        /// <summary>Добавляет ускорение от гравитации тел (вызывается из FlightAuthority).</summary>
        public void AddGravity(Vector2 acceleration) => gravityAccum += acceleration;

        public void Step(PilotCommand command, bool hasPilot, float deltaTime, Vector2? orbitVelocity = null, Vector2? routeSteerDir = null)
        {
            if (hasPilot && command.IsActive)
                CancelRoute();

            float previousHeading = Heading;
            Vector2 velocityTarget = Vector2.zero;
            if (orbitVelocity.HasValue)
            {
                Vector2 velocity = orbitVelocity.Value;
                float targetHeading = Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg;
                Heading = Mathf.MoveTowardsAngle(Heading, targetHeading, turnRate * deltaTime);
                float alignment = Mathf.Max(0f, Mathf.Cos(Mathf.DeltaAngle(Heading, targetHeading) * Mathf.Deg2Rad));
                velocityTarget.y = Mathf.Min(maxSpeed, velocity.magnitude) * alignment;
            }
            else if (RouteActive && Destination.HasValue)
            {
                Vector2 offset = Destination.Value - Position;
                float distance = offset.magnitude;
                if (distance <= arrivalRadius)
                {
                    WaypointCount--;
                    System.Array.Copy(Waypoints, 1, Waypoints, 0, WaypointCount);
                    if (WaypointCount == 0)
                    {
                        PauseRoute();
                        velocityTarget = Vector2.zero;
                    }
                }
                else
                {
                    Vector2 desiredDir = routeSteerDir.HasValue && routeSteerDir.Value.sqrMagnitude > 0.001f
                        ? routeSteerDir.Value.normalized
                        : offset / distance;
                    float targetHeading = Mathf.Atan2(desiredDir.x, desiredDir.y) * Mathf.Rad2Deg;
                    Heading = Mathf.MoveTowardsAngle(Heading, targetHeading, turnRate * deltaTime);
                    float headingError = Mathf.Abs(Mathf.DeltaAngle(Heading, targetHeading));
                    float turnSpeedFactor = Mathf.Lerp(RouteSpeedInTightTurn, 1f, 1f - headingError / 180f);
                    if (distance < arrivalRadius * 6f && headingError > 45f)
                        turnSpeedFactor *= Mathf.Clamp01(1f - (headingError - 45f) / 90f);
                    float approachSpeed = Mathf.Min(maxSpeed, Mathf.Sqrt(braking * distance));
                    // Tighten the turn near a waypoint so the ship can still reach it cleanly.
                    float turnRadiusSpeed = distance * turnRate * Mathf.Deg2Rad * RouteTurnRadiusMargin;
                    velocityTarget.y = Mathf.Min(approachSpeed * turnSpeedFactor, turnRadiusSpeed);
                }
            }
            else if (hasPilot)
            {
                Heading = Mathf.Repeat(Heading + command.Turn * turnRate * deltaTime, 360f);
                velocityTarget = Vector2.ClampMagnitude(new Vector2(command.Strafe, command.Throttle), 1f) * maxSpeed;
                Pitch = Mathf.Clamp(Pitch + command.Pitch * turnRate * deltaTime, -maxPitch, maxPitch);
            }

            if (!hasPilot || orbitVelocity.HasValue || RouteActive)
                Pitch = Mathf.MoveTowards(Pitch, 0f, turnRate * deltaTime);

            // Небольшой вертикальный коридор ±AltitudeLimit для иллюзии объёма полёта.
            float verticalInput = hasPilot && !orbitVelocity.HasValue && !RouteActive ? -command.Pitch : 0f;
            float pitchClimb = -Mathf.Sin(Pitch * Mathf.Deg2Rad) * (Mathf.Abs(localVelocity.y) * .28f + .45f);
            float climbRate = pitchClimb + verticalInput * 1.4f;
            if (Mathf.Abs(climbRate) > .01f)
                Altitude = Mathf.Clamp(Altitude + climbRate * deltaTime, -AltitudeLimit, AltitudeLimit);
            else if (Mathf.Abs(Pitch) < .5f)
                Altitude = Mathf.MoveTowards(Altitude, 0f, .2f * deltaTime);

            float yawRate = Mathf.DeltaAngle(previousHeading, Heading) / deltaTime;
            float bankTarget = -maxBank * Mathf.Clamp(yawRate / turnRate, -1f, 1f);
            Bank = Mathf.Lerp(Bank, bankTarget, 1f - Mathf.Exp(-5.5f * deltaTime));

            // Плавная физика разгона и торможения без резких рывков и скольжения.
            bool brakingNow = velocityTarget.sqrMagnitude < localVelocity.sqrMagnitude ||
                              Vector2.Dot(localVelocity, velocityTarget) < 0f;
            float stopRate = Inertia <= .001f ? 10000f : braking / Inertia;
            float rate = brakingNow ? stopRate : acceleration * .82f;
            localVelocity = Vector2.MoveTowards(localVelocity, velocityTarget, rate * deltaTime);

            float radians = Heading * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            var right = new Vector2(forward.y, -forward.x);

            // Гравитация задаётся в мировых координатах — проецируем на локальные оси корабля.
            if (gravityAccum.sqrMagnitude > 0f)
            {
                localVelocity += new Vector2(Vector2.Dot(gravityAccum, right), Vector2.Dot(gravityAccum, forward)) * deltaTime;
                gravityAccum = Vector2.zero;
            }

            Vector2 next = Position + (right * localVelocity.x + forward * localVelocity.y) * deltaTime;
            Position = Vector2.Min(SectorLimit, Vector2.Max(-SectorLimit, next));
        }
    }
}