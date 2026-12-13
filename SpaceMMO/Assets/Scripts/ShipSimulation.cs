using UnityEngine;

namespace SpaceMMO
{
    public readonly struct PilotCommand
    {
        public readonly float Throttle;
        public readonly float Turn;

        public PilotCommand(float throttle, float turn)
        {
            Throttle = Mathf.Clamp(throttle, -1f, 1f);
            Turn = Mathf.Clamp(turn, -1f, 1f);
        }
    }

    public sealed class ShipSimulation
    {
        private readonly float maxSpeed;
        private readonly float acceleration;
        private readonly float braking;
        private readonly float turnRate;
        private readonly float arrivalRadius;
        private readonly Vector2 spawn;
        private readonly float spawnHeading;

        public Vector2 Position { get; private set; }
        public float Heading { get; private set; }
        public float Speed { get; private set; }
        public Vector2? Destination { get; private set; }
        public bool RouteActive { get; private set; }

        public ShipSimulation(Vector2 position, float heading, float maxSpeed,
            float acceleration, float braking, float turnRate, float arrivalRadius)
        {
            Position = spawn = position;
            Heading = spawnHeading = heading;
            this.maxSpeed = maxSpeed;
            this.acceleration = acceleration;
            this.braking = braking;
            this.turnRate = turnRate;
            this.arrivalRadius = arrivalRadius;
        }

        public void Respawn()
        {
            StopAt(spawn, spawnHeading);
        }

        internal void StopAt(Vector2 position, float heading)
        {
            Position = position;
            Heading = heading;
            Speed = 0f;
            Destination = null;
            PauseRoute();
        }

        public void SetDestination(Vector2 destination)
        {
            Destination = destination;
            ResumeRoute();
        }

        public void ResumeRoute() => RouteActive = Destination.HasValue;

        public void PauseRoute() => RouteActive = false;

        public void Step(PilotCommand command, bool hasPilot, float deltaTime, Vector2? orbitVelocity = null)
        {
            if (hasPilot && (command.Throttle != 0f || command.Turn != 0f))
                PauseRoute();

            float speedTarget = 0f;
            if (orbitVelocity.HasValue)
            {
                Vector2 velocity = orbitVelocity.Value;
                float targetHeading = Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg;
                Heading = Mathf.MoveTowardsAngle(Heading, targetHeading, turnRate * deltaTime);
                float alignment = Mathf.Max(0f, Mathf.Cos(Mathf.DeltaAngle(Heading, targetHeading) * Mathf.Deg2Rad));
                speedTarget = Mathf.Min(maxSpeed, velocity.magnitude) * alignment;
            }
            else if (RouteActive && Destination.HasValue)
            {
                Vector2 offset = Destination.Value - Position;
                float distance = offset.magnitude;
                if (distance <= arrivalRadius)
                {
                    if (Speed <= braking * deltaTime)
                    {
                        Speed = 0f;
                        Destination = null;
                        PauseRoute();
                        return;
                    }
                }
                else
                {
                    float targetHeading = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
                    Heading = Mathf.MoveTowardsAngle(Heading, targetHeading, turnRate * deltaTime);
                    if (Mathf.Abs(Mathf.DeltaAngle(Heading, targetHeading)) <= 12f)
                        speedTarget = Mathf.Min(maxSpeed, Mathf.Sqrt(braking * distance));
                }
            }
            else if (hasPilot)
            {
                Heading = Mathf.Repeat(Heading + command.Turn * turnRate * deltaTime, 360f);
                speedTarget = command.Throttle > 0f ? maxSpeed * command.Throttle
                    : command.Throttle < 0f ? 0f : Speed;
            }

            float rate = speedTarget > Speed ? acceleration : braking;
            Speed = Mathf.MoveTowards(Speed, speedTarget, rate * deltaTime);
            float radians = Heading * Mathf.Deg2Rad;
            Position += new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * (Speed * deltaTime);
        }
    }
}
