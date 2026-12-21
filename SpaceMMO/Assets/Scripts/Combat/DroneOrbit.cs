using UnityEngine;

namespace SpaceMMO
{
    internal sealed class DroneOrbit
    {
        private enum Maneuver { Engage, StrafeLeft, StrafeRight, BreakOff }

        private readonly Vector2 center;
        private readonly Vector2 path;
        private readonly float angularSpeed;
        private readonly float flightSpeed;
        private readonly Vector3 radii;
        private float angle;
        private Vector2 velocity;
        private bool offRoute;
        private Maneuver maneuver;
        private float maneuverTimer;
        private float targetAltitude;
        private float altitudeVelocity;
        private uint seed;
        private const float AltitudeBand = 2.2f;

        public float Heading { get; private set; }
        public float Altitude { get; private set; }

        public Vector2 Center => center;
        internal DroneOrbit At(Vector2 location) => new DroneOrbit(location, path,
            2f * Mathf.PI / angularSpeed, flightSpeed, radii);

        public Vector2 Position { get; private set; }

        public DroneOrbit(Vector2 center, Vector2 path, float period, float flightSpeed, Vector3 radii)
        {
            this.center = center;
            this.path = path;
            this.flightSpeed = flightSpeed;
            this.radii = radii;
            angularSpeed = 2f * Mathf.PI / period;
            Position = center + new Vector2(path.x, 0f);
            seed = (uint)(Mathf.Abs(Mathf.RoundToInt(center.x * 73f + center.y * 139f)) + 17);
        }

        private float NextRand()
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 8) & 0xFFFF) / 65535f;
        }

        public float Radius(byte preset) => radii[preset];

        public Vector2 PredictPosition(float seconds)
        {
            if (offRoute) return Position + velocity * seconds;
            float projected = angle + angularSpeed * seconds;
            return center + new Vector2(path.x * Mathf.Cos(projected), path.y * Mathf.Sin(projected));
        }

        private float AngleAt(float seconds) =>
            Mathf.Repeat(angularSpeed * seconds, 2f * Mathf.PI);

        public Vector2 PositionAt(float seconds)
        {
            float phase = AngleAt(seconds);
            return center + new Vector2(path.x * Mathf.Cos(phase), path.y * Mathf.Sin(phase));
        }

        public void SetTime(float seconds)
        {
            offRoute = false;
            angle = AngleAt(seconds);
            float sine = Mathf.Sin(angle);
            float cosine = Mathf.Cos(angle);
            Position = center + new Vector2(path.x * cosine, path.y * sine);
            velocity = new Vector2(-path.x * sine, path.y * cosine) * angularSpeed;
        }

        public void StepMob(float time, float dt, MobDefinition mob, MobMotion fallback, Vector2 ship, bool engaged, bool alive, bool fleeing, float maxRange)
        {
            Vector2 offset = ship - Position;
            float distance = offset.magnitude;
            Vector2 radial = distance > .001f ? offset / distance : Vector2.up;
            Vector2 tangent = new(radial.y, -radial.x);
            float speed = mob != null ? mob.speed : fallback.speed;
            float acceleration = mob != null ? mob.acceleration : fallback.acceleration;
            var tactic = mob != null ? mob.tactic : fallback.tactic;

            maneuverTimer -= dt;
            if (maneuverTimer <= 0f)
            {
                maneuverTimer = 2.4f + NextRand() * 2.8f;
                float r = NextRand();
                maneuver = r < .35f ? Maneuver.Engage : r < .62f ? Maneuver.StrafeLeft : r < .86f ? Maneuver.StrafeRight : Maneuver.BreakOff;
                targetAltitude = (NextRand() * 2f - 1f) * AltitudeBand;
            }

            Vector2 home = PositionAt(time);
            if (!alive || (!engaged && (!offRoute || Vector2.Distance(Position, home) <= speed * dt + .05f)))
            {
                SetTime(time);
                if (!alive) targetAltitude = 0f;
            }
            else
            {
                offRoute = true;
                Vector2 desired = Vector2.ClampMagnitude(home - Position, 1f);
                if (engaged)
                {
                    float range = (mob != null ? mob.preferredRange : fallback.preferredRange);
                    if (maxRange > 0) range = Mathf.Min(range, maxRange * .9f);
                    float correction = Mathf.Clamp((distance - range) / Mathf.Max(1f, range * .3f), -1f, 1f);

                    if (maneuver == Maneuver.BreakOff || distance < range * .55f)
                    {
                        // Кратковременный отрыв/разворот после сближения для следующего захода.
                        desired = (-radial * .75f + tangent * .65f).normalized;
                    }
                    else if (tactic == MobTactic.Orbit)
                    {
                        float dirSign = maneuver == Maneuver.StrafeLeft ? -1f : 1f;
                        desired = (radial * correction + tangent * (dirSign * .72f * (1f - Mathf.Abs(correction) * .5f))).normalized;
                    }
                    else
                    {
                        float jink = maneuver == Maneuver.StrafeLeft ? -.45f : maneuver == Maneuver.StrafeRight ? .45f : 0f;
                        desired = (radial * Mathf.Max(correction, .1f) + tangent * jink).normalized;
                    }
                }
                if (fleeing && engaged)
                {
                    desired = (-radial + tangent * .35f).normalized;
                    targetAltitude = AltitudeBand * .8f;
                }
                velocity = Vector2.MoveTowards(velocity, desired * speed, acceleration * dt);
                Position += velocity * dt;
            }

            Vector2 facing = engaged && maneuver != Maneuver.BreakOff ? offset : velocity;
            if (facing.sqrMagnitude > .0001f)
                Heading = Mathf.MoveTowardsAngle(Heading, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, (mob != null ? mob.turnRate : fallback.turnRate) * dt);

            float altDelta = targetAltitude - Altitude;
            float desiredAltVel = Mathf.Clamp(altDelta * 1.4f, -1.6f, 1.6f);
            altitudeVelocity = Mathf.MoveTowards(altitudeVelocity, desiredAltVel, 2.4f * dt);
            Altitude = Mathf.Clamp(Altitude + altitudeVelocity * dt, -AltitudeBand, AltitudeBand);
        }

        public Vector2 Steer(Vector2 shipPosition, float radius)
        {
            Vector2 offset = shipPosition - Position;
            float distance = offset.magnitude;
            Vector2 radial = distance > 0.01f ? offset / distance : Vector2.up;
            Vector2 tangent = new Vector2(radial.y, -radial.x);
            float error = (distance - radius) / radius;
            float correction = Mathf.Clamp(error * 2f, -1.25f, 2f);
            return (tangent - radial * correction).normalized * flightSpeed + velocity;
        }
    }
}
