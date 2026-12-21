using UnityEngine;

namespace SpaceMMO
{
    internal sealed class DroneOrbit
    {
        private enum Maneuver { Intercept, FlankLeft, FlankRight, EvadeJink, BreakOff }
        public enum BehaviorStyle : byte { Scout, Interceptor, Escort, Heavy }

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
        private float jinkPhase;
        private float targetAltitude;
        private float altitudeVelocity;
        private float hitCooldown;
        private uint seed;
        private const float AltitudeBand = 2.2f;

        public BehaviorStyle Style { get; set; } = BehaviorStyle.Scout;
        public float Heading { get; private set; }
        public float Altitude { get; private set; }

        public Vector2 Center => center;
        internal DroneOrbit At(Vector2 location, BehaviorStyle style = BehaviorStyle.Scout) =>
            new DroneOrbit(location, path, 2f * Mathf.PI / angularSpeed, flightSpeed, radii) { Style = style };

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

        public void ReactToHit()
        {
            if (hitCooldown > 0f) return;
            hitCooldown = 1.6f;
            float r = NextRand();
            maneuver = Style == BehaviorStyle.Heavy
                ? (r < .5f ? Maneuver.FlankLeft : Maneuver.FlankRight)
                : (r < .45f ? Maneuver.EvadeJink : r < .75f ? Maneuver.BreakOff : Maneuver.FlankLeft);
            maneuverTimer = 1.4f + NextRand() * 1.4f;
            targetAltitude = (NextRand() * 2f - 1f) * AltitudeBand;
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
            if (hitCooldown > 0f) hitCooldown -= dt;
            jinkPhase += dt * (Style == BehaviorStyle.Interceptor ? 2.4f : 1.5f);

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
                float r = NextRand();
                switch (Style)
                {
                    case BehaviorStyle.Interceptor:
                        maneuverTimer = 1.6f + NextRand() * 1.8f;
                        maneuver = r < .32f ? Maneuver.EvadeJink : r < .60f ? Maneuver.FlankLeft : r < .86f ? Maneuver.FlankRight : Maneuver.BreakOff;
                        break;
                    case BehaviorStyle.Heavy:
                        maneuverTimer = 3.2f + NextRand() * 2.5f;
                        maneuver = r < .45f ? Maneuver.FlankLeft : r < .90f ? Maneuver.FlankRight : Maneuver.Intercept;
                        break;
                    default:
                        maneuverTimer = 2.0f + NextRand() * 2.2f;
                        maneuver = r < .28f ? Maneuver.Intercept : r < .55f ? Maneuver.FlankLeft : r < .80f ? Maneuver.FlankRight : Maneuver.EvadeJink;
                        break;
                }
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
                    float range = mob != null ? mob.preferredRange : fallback.preferredRange;
                    if (maxRange > 0) range = Mathf.Min(range, maxRange * .9f);
                    float correction = Mathf.Clamp((distance - range) / Mathf.Max(1f, range * .32f), -1f, 1f);

                    if (maneuver == Maneuver.BreakOff || distance < range * .52f)
                    {
                        float side = (seed & 1) == 0 ? 1f : -1f;
                        desired = (-radial * .72f + tangent * (.68f * side)).normalized;
                    }
                    else if (maneuver == Maneuver.EvadeJink)
                    {
                        // Противоракетный зигзаг с заходом во фланг.
                        float jink = Mathf.Sin(jinkPhase) * 1.15f;
                        desired = (radial * Mathf.Max(correction, .25f) + tangent * jink).normalized;
                    }
                    else if (tactic == MobTactic.Orbit || Style == BehaviorStyle.Heavy || Style == BehaviorStyle.Escort)
                    {
                        float dirSign = maneuver == Maneuver.FlankLeft ? -1f : 1f;
                        desired = (radial * correction + tangent * (dirSign * .82f * (1f - Mathf.Abs(correction) * .45f))).normalized;
                    }
                    else
                    {
                        float dirSign = maneuver == Maneuver.FlankLeft ? -.6f : maneuver == Maneuver.FlankRight ? .6f : 0f;
                        desired = (radial * Mathf.Max(correction, .15f) + tangent * dirSign).normalized;
                    }
                }
                if (fleeing && engaged)
                {
                    desired = (-radial + tangent * .45f).normalized;
                    targetAltitude = AltitudeBand * .85f;
                }
                float speedBoost = maneuver == Maneuver.EvadeJink || maneuver == Maneuver.BreakOff ? 1.18f : 1f;
                velocity = Vector2.MoveTowards(velocity, desired * (speed * speedBoost), acceleration * 1.25f * dt);
                Position += velocity * dt;
            }

            Vector2 facing = engaged && maneuver != Maneuver.BreakOff && maneuver != Maneuver.EvadeJink ? offset : velocity;
            if (facing.sqrMagnitude > .0001f)
                Heading = Mathf.MoveTowardsAngle(Heading, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, (mob != null ? mob.turnRate : fallback.turnRate) * dt);

            float altDelta = targetAltitude - Altitude;
            float desiredAltVel = Mathf.Clamp(altDelta * 1.5f, -1.7f, 1.7f);
            altitudeVelocity = Mathf.MoveTowards(altitudeVelocity, desiredAltVel, 2.5f * dt);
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
