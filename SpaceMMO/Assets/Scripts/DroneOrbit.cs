using UnityEngine;

namespace SpaceMMO
{
    internal sealed class DroneOrbit
    {
        private readonly Vector2 center;
        private readonly Vector2 path;
        private readonly float angularSpeed;
        private readonly float flightSpeed;
        private readonly Vector3 radii;
        private float angle;
        private Vector2 velocity;
        private bool offRoute;
        public float Heading { get; private set; }
        public float Altitude { get; private set; }
        private readonly float altitudePhase;
        private const float AltitudeBand = 2.2f;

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
            altitudePhase = (center.x * 0.37f + center.y * 0.73f) % (2f * Mathf.PI);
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
            float speed = mob != null ? mob.speed : fallback.speed;
            float acceleration = mob != null ? mob.acceleration : fallback.acceleration;
            var tactic = mob != null ? mob.tactic : fallback.tactic;
            Vector2 home = PositionAt(time);
            if (!alive || (!engaged && (!offRoute || Vector2.Distance(Position, home) <= speed * dt + .05f)))
                SetTime(time);
            else
            {
                offRoute = true;
                Vector2 desired = Vector2.ClampMagnitude(home - Position, 1f);
                if (engaged)
                {
                    float range = (mob != null ? mob.preferredRange : fallback.preferredRange);
                    if (maxRange > 0) range = Mathf.Min(range, maxRange * .9f);
                    float correction = Mathf.Clamp((distance - range) / Mathf.Max(1f, range * .3f), -1f, 1f);
                    desired = radial * correction;
                    if (tactic == MobTactic.Orbit)
                        desired += new Vector2(radial.y, -radial.x) * (.65f * (1f - Mathf.Abs(correction)));
                    else if (tactic == MobTactic.Chase && correction < 0f)
                        desired = Vector2.zero;
                }
                if (fleeing && engaged) desired = -radial;
                velocity = Vector2.MoveTowards(velocity, desired * speed, acceleration * dt);
                Position += velocity * dt;
            }
            Vector2 facing = engaged ? offset : velocity;
            if (facing.sqrMagnitude > .0001f)
                Heading = Mathf.MoveTowardsAngle(Heading, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, (mob != null ? mob.turnRate : fallback.turnRate) * dt);
            float targetAlt = alive ? Mathf.Sin(time * .45f + altitudePhase) * AltitudeBand : 0f;
            Altitude = Mathf.MoveTowards(Altitude, targetAlt, 1.5f * dt);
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
