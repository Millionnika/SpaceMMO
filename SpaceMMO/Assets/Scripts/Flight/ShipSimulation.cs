using UnityEngine;

namespace SpaceMMO
{
    public enum HeightCommand : byte { Hold, Up, Down, Center }

    public readonly struct PilotCommand
    {
        public readonly float Throttle;
        public readonly float Turn;
        public readonly float Strafe;
        public readonly float Pitch;
        public readonly HeightCommand Height;
        public bool IsActive => Throttle != 0f || Turn != 0f || Strafe != 0f || Pitch != 0f;
        public bool BreaksAutopilot => Mathf.Abs(Throttle) > 0.01f || Mathf.Abs(Turn) > 0.01f || Mathf.Abs(Strafe) > 0.01f;

        public PilotCommand(float throttle, float turn, float strafe, float pitch, HeightCommand height = HeightCommand.Hold)
        {
            Throttle = Mathf.Clamp(throttle, -1f, 1f);
            Turn = Mathf.Clamp(turn, -1f, 1f);
            Strafe = Mathf.Clamp(strafe, -1f, 1f);
            Height = height;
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
        private Vector2 spawn;
        private float spawnHeading;

        public Vector2 Position { get; private set; }
        public float Altitude { get; private set; }
        public float Heading { get; private set; }
        public const float AltitudeLimit = 2.5f;
        private const float LiftSpeed = 1.4f;
        private const float CenterSpeed = 2f;
        private bool centering;
        private readonly float maxPitch;
        private readonly float maxBank;
        private Vector2 localVelocity;
        private float angularVelocity;
        private Vector2 smoothedSteerDir;
        public Vector2 Velocity
        {
            get
            {
                float yaw = Heading * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)) * localVelocity.x
                    + new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * localVelocity.y;
            }
        }
        public float Speed => localVelocity.magnitude;
        public float MaxSpeed => maxSpeed;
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

        internal void SetRespawnPoint(Vector2 position, float heading)
        {
            spawn = position;
            spawnHeading = heading;
        }

        internal void StopAt(Vector2 position, float heading)
        {
            Position = position;
            Altitude = 0f;
            centering = false;
            Heading = heading;
            localVelocity = Vector2.zero;
            angularVelocity = 0f;
            smoothedSteerDir = Vector2.zero;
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

        private void SteerHeadingSmooth(float targetHeading, float deltaTime, float accelScale = 1f)
        {
            float maxTurn = Mathf.Max(1f, turnRate);
            float angularAccel = maxTurn * 3.8f * accelScale;
            float error = Mathf.DeltaAngle(Heading, targetHeading);
            float absErr = Mathf.Abs(error);
            if (absErr < 0.05f && Mathf.Abs(angularVelocity) < 1f)
            {
                angularVelocity = 0f;
                Heading = Mathf.Repeat(targetHeading, 360f);
                return;
            }

            float brakeLimit = Mathf.Sqrt(2f * angularAccel * absErr);
            float desiredRate = Mathf.Clamp(error * 4.2f, -maxTurn, maxTurn);
            if (Mathf.Abs(desiredRate) > brakeLimit)
                desiredRate = brakeLimit * Mathf.Sign(error);

            angularVelocity = Mathf.MoveTowards(angularVelocity, desiredRate, angularAccel * deltaTime);
            Heading = Mathf.Repeat(Heading + angularVelocity * deltaTime, 360f);
        }

        public void Step(PilotCommand command, bool hasPilot, float deltaTime, Vector2? orbitVelocity = null, Vector2? routeSteerDir = null)
        {
            if (hasPilot && command.BreaksAutopilot)
                CancelRoute();

            Vector2 velocityTarget = Vector2.zero;
            if (orbitVelocity.HasValue)
            {
                Vector2 velocity = orbitVelocity.Value;
                Vector2 desiredDir = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : new Vector2(Mathf.Sin(Heading * Mathf.Deg2Rad), Mathf.Cos(Heading * Mathf.Deg2Rad));
                if (smoothedSteerDir.sqrMagnitude < 0.001f) smoothedSteerDir = desiredDir;
                else smoothedSteerDir = Vector2.Lerp(smoothedSteerDir, desiredDir, 1f - Mathf.Exp(-6.5f * deltaTime)).normalized;

                float targetHeading = Mathf.Atan2(smoothedSteerDir.x, smoothedSteerDir.y) * Mathf.Rad2Deg;
                SteerHeadingSmooth(targetHeading, deltaTime);
                float headingError = Mathf.Abs(Mathf.DeltaAngle(Heading, targetHeading));
                float alignment = Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - headingError / 120f)));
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
                    Vector2 rawDir = routeSteerDir.HasValue && routeSteerDir.Value.sqrMagnitude > 0.001f
                        ? routeSteerDir.Value.normalized
                        : offset / distance;
                    if (smoothedSteerDir.sqrMagnitude < 0.001f) smoothedSteerDir = rawDir;
                    else smoothedSteerDir = Vector2.Lerp(smoothedSteerDir, rawDir, 1f - Mathf.Exp(-6.5f * deltaTime)).normalized;

                    float targetHeading = Mathf.Atan2(smoothedSteerDir.x, smoothedSteerDir.y) * Mathf.Rad2Deg;
                    SteerHeadingSmooth(targetHeading, deltaTime);
                    float headingError = Mathf.Abs(Mathf.DeltaAngle(Heading, targetHeading));
                    float turnSpeedFactor = Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(1f, 0f, headingError / 135f));
                    float approachSpeed = WaypointCount <= 1
                        ? Mathf.Min(maxSpeed, Mathf.Sqrt(Mathf.Max(0.1f, braking) * 1.45f * distance))
                        : maxSpeed;
                    velocityTarget.y = approachSpeed * turnSpeedFactor;
                }
            }
            else if (hasPilot)
            {
                smoothedSteerDir = Vector2.zero;
                float desiredRate = command.Turn * turnRate;
                angularVelocity = Mathf.MoveTowards(angularVelocity, desiredRate, turnRate * 9f * deltaTime);
                Heading = Mathf.Repeat(Heading + angularVelocity * deltaTime, 360f);
                velocityTarget = Vector2.ClampMagnitude(new Vector2(command.Strafe, command.Throttle), 1f) * maxSpeed;
                Pitch = Mathf.Clamp(Pitch + command.Pitch * turnRate * deltaTime, -maxPitch, maxPitch);
            }
            else
            {
                smoothedSteerDir = Vector2.zero;
                angularVelocity = Mathf.MoveTowards(angularVelocity, 0f, turnRate * 4f * deltaTime);
                Heading = Mathf.Repeat(Heading + angularVelocity * deltaTime, 360f);
            }

            if (!hasPilot || orbitVelocity.HasValue || RouteActive)
                Pitch = Mathf.MoveTowards(Pitch, 0f, turnRate * deltaTime);

            var height = hasPilot ? command.Height : HeightCommand.Hold;
            if (height == HeightCommand.Center)
                centering = true;
            else if (!hasPilot || height != HeightCommand.Hold || command.Pitch != 0f)
                centering = false;

            if (centering)
            {
                Pitch = Mathf.MoveTowards(Pitch, 0f, turnRate * deltaTime);
                Altitude = Mathf.MoveTowards(Altitude, 0f, CenterSpeed * deltaTime);
                centering = Pitch != 0f || Altitude != 0f;
            }
            else
            {
                float climbRate = height switch
                {
                    HeightCommand.Up => LiftSpeed,
                    HeightCommand.Down => -LiftSpeed,
                    _ => -Mathf.Sin(Pitch * Mathf.Deg2Rad) * Mathf.Abs(localVelocity.y) * .28f
                };
                Altitude = Mathf.Clamp(Altitude + climbRate * deltaTime, -AltitudeLimit, AltitudeLimit);
            }

            float bankTarget = -maxBank * Mathf.Clamp(angularVelocity / Mathf.Max(1f, turnRate), -1f, 1f);
            Bank = Mathf.Lerp(Bank, bankTarget, 1f - Mathf.Exp(-6f * deltaTime));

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
