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
        public float Heading { get; private set; }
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
            Heading = heading;
            localVelocity = Vector2.zero;
            Pitch = Bank = 0f;
            CancelRoute();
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

        public void Step(PilotCommand command, bool hasPilot, float deltaTime, Vector2? orbitVelocity = null)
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
                    if (Speed <= braking * deltaTime)
                    {
                        localVelocity = Vector2.zero;
                        WaypointCount--;
                        System.Array.Copy(Waypoints, 1, Waypoints, 0, WaypointCount);
                        if (WaypointCount == 0) PauseRoute();
                    }
                }
                else
                {
                    float targetHeading = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
                    Heading = Mathf.MoveTowardsAngle(Heading, targetHeading, turnRate * deltaTime);
                    float headingError = Mathf.Abs(Mathf.DeltaAngle(Heading, targetHeading));
                    float turnSpeedFactor = Mathf.Lerp(RouteSpeedInTightTurn, 1f, 1f - headingError / 180f);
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

            float yawRate = Mathf.DeltaAngle(previousHeading, Heading) / deltaTime;
            float bankTarget = -maxBank * Mathf.Clamp(yawRate / turnRate, -1f, 1f);
            Bank = Mathf.Lerp(Bank, bankTarget, 1f - Mathf.Exp(-8f * deltaTime));

            float rate = velocityTarget.sqrMagnitude > localVelocity.sqrMagnitude ? acceleration : braking;
            localVelocity = Vector2.MoveTowards(localVelocity, velocityTarget, rate * deltaTime);
            float radians = Heading * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            var right = new Vector2(forward.y, -forward.x);
            Vector2 next = Position + (right * localVelocity.x + forward * localVelocity.y) * deltaTime;
            Position = Vector2.Min(SectorLimit, Vector2.Max(-SectorLimit, next));
        }
    }
}
