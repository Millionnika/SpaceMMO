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
        private float patrolAltitude;
        private float angularVelocity;
        private float avoidSideMemory;
        private Vector2 smoothedDesired;
        private Vector2 smoothedFacing;
        private float hitCooldown;
        private uint seed;
        private const float AltitudeBand = 1.05f;
        private const float PatrolAltitudeBand = .35f;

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
            seed = (uint)(Mathf.Abs(Mathf.RoundToInt(center.x * 73f + center.y * 139f)) + 17);
            patrolAltitude = (NextRand() * 2f - 1f) * PatrolAltitudeBand;
            targetAltitude = patrolAltitude;
            SetTime(0f);
        }

        private float NextRand()
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 8) & 0xFFFF) / 65535f;
        }

        public Vector2? PatrolGoal { get; set; }
        public void Deploy(Vector2 point)
        {
            SetTime(0);
            Position = point;
            offRoute = true;
            velocity = Vector2.zero;
            Altitude = altitudeVelocity = 0;
            targetAltitude = patrolAltitude;
            hitCooldown = maneuverTimer = 0;
        }

        internal void Resume(Vector2 position, float heading, float altitude)
        {
            Deploy(position);
            Heading = heading;
            Altitude = altitude;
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
            Vector2 dir = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.up;
            Heading = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            angularVelocity = 0f;
            smoothedDesired = dir;
            smoothedFacing = dir;
        }

        public void StepMob(float time, float dt, MobDefinition mob, MobMotion fallback, Vector2 ship, bool engaged, bool alive, bool fleeing, float maxRange,
            SpaceBody[] bodies = null, Vector2? wingmanPos = null, float shieldFraction = 1f)
        {
            if (hitCooldown > 0f) hitCooldown -= dt;
            jinkPhase += dt * (Style == BehaviorStyle.Interceptor ? 1.35f : 0.95f);

            Vector2 offset = ship - Position;
            float distance = offset.magnitude;
            Vector2 radial = distance > .001f ? offset / distance : Vector2.up;
            Vector2 tangent = new(radial.y, -radial.x);
            float speed = mob != null ? mob.speed : fallback.speed;
            float acceleration = mob != null ? mob.acceleration : fallback.acceleration;
            var tactic = mob != null ? mob.tactic : fallback.tactic;

            if (engaged && shieldFraction < 0.22f && Style != BehaviorStyle.Heavy && maneuver != Maneuver.BreakOff && hitCooldown <= 0f)
            {
                maneuver = Maneuver.BreakOff;
                maneuverTimer = 2.1f;
                targetAltitude = (NextRand() > .5f ? 1f : -1f) * AltitudeBand * 0.85f;
            }

            if (engaged)
            {
                maneuverTimer -= dt;
            }
            else
            {
                maneuverTimer = 0f;
                targetAltitude = patrolAltitude;
            }
            if (engaged && maneuverTimer <= 0f)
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

            Vector2 home = PatrolGoal ?? PositionAt(time);
            if (!alive)
            {
                SetTime(time);
                targetAltitude = 0f;
            }
            else
            {
                offRoute = true;
                Vector2 toHome = home - Position;
                Vector2 desired = toHome.sqrMagnitude > 0.04f ? toHome.normalized : tangent;
                float moveSpeed = speed * 0.72f;
                float sidePref = (seed & 1) == 0 ? 1f : -1f;

                if (engaged)
                {
                    float range = mob != null ? mob.preferredRange : fallback.preferredRange;
                    if (maxRange > 0) range = Mathf.Min(range, maxRange * .9f);
                    float correction = Mathf.Clamp((distance - range) / Mathf.Max(1f, range * .32f), -1f, 1f);

                    if (distance > range * 1.15f && !fleeing)
                    {
                        // Активное сближение до дистанции огня — без холостых разворотов и бегства вдалеке.
                        desired = (radial * 0.94f + tangent * (0.28f * sidePref)).normalized;
                        moveSpeed = speed * 1.18f;
                    }
                    else if (maneuver == Maneuver.BreakOff || distance < range * .52f)
                    {
                        desired = (-radial * .72f + tangent * (.68f * sidePref)).normalized;
                        moveSpeed = speed * 1.14f;
                    }
                    else if (maneuver == Maneuver.EvadeJink)
                    {
                        // Плавный противоракетный синусоидальный заход во фланг.
                        float jink = Mathf.Sin(jinkPhase) * 0.85f;
                        desired = (radial * Mathf.Max(correction, .25f) + tangent * jink).normalized;
                        moveSpeed = speed * 1.15f;
                    }
                    else if (tactic == MobTactic.Chase)
                    {
                        float dirSign = maneuver == Maneuver.FlankLeft ? -.45f : maneuver == Maneuver.FlankRight ? .45f : 0f;
                        desired = (radial * Mathf.Max(correction, .35f) + tangent * dirSign).normalized;
                        moveSpeed = speed * 1.10f;
                    }
                    else if (tactic == MobTactic.Orbit || Style == BehaviorStyle.Heavy || Style == BehaviorStyle.Escort)
                    {
                        float dirSign = maneuver == Maneuver.FlankLeft ? -1f : 1f;
                        desired = (radial * correction + tangent * (dirSign * .82f * (1f - Mathf.Abs(correction) * .45f))).normalized;
                        moveSpeed = speed;
                    }
                    else
                    {
                        float dirSign = maneuver == Maneuver.FlankLeft ? -.6f : maneuver == Maneuver.FlankRight ? .6f : 0f;
                        desired = (radial * Mathf.Max(correction, .15f) + tangent * dirSign).normalized;
                        moveSpeed = speed;
                    }
                }
                else if (PatrolGoal.HasValue)
                {
                    desired = toHome.normalized;
                    float brakingSpeed = Mathf.Sqrt(Mathf.Max(0, 1.4f * acceleration * toHome.magnitude));
                    moveSpeed = Mathf.Min(speed, Mathf.Min(brakingSpeed, toHome.magnitude * 2));
                }
                else
                {
                    // Плавное движение по эллипсу патруля с реальной касательной скоростью (без кружения на месте).
                    float phase = AngleAt(time);
                    Vector2 ellipseVel = new Vector2(-path.x * Mathf.Sin(phase), path.y * Mathf.Cos(phase)) * angularSpeed;
                    Vector2 patrolFlow = ellipseVel + toHome * 0.75f;
                    if (patrolFlow.sqrMagnitude > 0.0001f)
                    {
                        desired = patrolFlow.normalized;
                        moveSpeed = Mathf.Clamp(patrolFlow.magnitude, 0.25f, speed * 0.75f);
                    }
                    else
                    {
                        desired = new Vector2(Mathf.Sin(Heading * Mathf.Deg2Rad), Mathf.Cos(Heading * Mathf.Deg2Rad));
                        moveSpeed = Mathf.Max(0.25f, ellipseVel.magnitude);
                    }
                }

                if (fleeing && engaged)
                {
                    desired = (-radial + tangent * .45f).normalized;
                    targetAltitude = patrolAltitude + (patrolAltitude >= 0f ? .72f : -.72f);
                    moveSpeed = speed * 1.15f;
                }

                // Не прилипаем к напарнику и не сталкиваемся вплотную с игроком; плавно облетаем астероиды, планеты и станции.
                Vector2? avoidBuddy = wingmanPos;
                float avoidRadius = wingmanPos.HasValue ? 3.6f : 0f;
                if (engaged && distance < 5.2f)
                {
                    avoidBuddy = ship;
                    avoidRadius = 3.5f;
                }
                desired = SpaceBody.SteerAroundObstacles(Position, desired, moveSpeed, 1.35f, bodies, ref avoidSideMemory, avoidBuddy, avoidRadius, sidePref);
                if (smoothedDesired.sqrMagnitude < 0.001f) smoothedDesired = desired;
                else smoothedDesired = Vector2.Lerp(smoothedDesired, desired, 1f - Mathf.Exp(-3.8f * dt)).normalized;

                velocity = Vector2.MoveTowards(velocity, smoothedDesired * moveSpeed, acceleration * 1.05f * dt);
                Position += velocity * dt;

                if (bodies != null)
                {
                    for (int b = 0; b < bodies.Length; b++)
                    {
                        var body = bodies[b];
                        if (body == null || !body.IsSolid) continue;
                        if (body.TryResolveCollision(Position, Altitude, 1.35f, out Vector2 resolvedPos, out Vector2 normal))
                        {
                            Position = resolvedPos;
                            float inward = Vector2.Dot(velocity, normal);
                            if (inward < 0f) velocity -= normal * inward;
                        }
                    }
                }
            }

            Vector2 rawFacing = engaged && maneuver != Maneuver.BreakOff && maneuver != Maneuver.EvadeJink && distance < (maxRange > 0f ? maxRange * 1.15f : 22f)
                ? Vector2.Lerp(velocity.sqrMagnitude > 0.01f ? velocity.normalized : radial, offset.normalized, 0.72f)
                : velocity;
            if (rawFacing.sqrMagnitude > .0001f)
            {
                Vector2 targetFace = rawFacing.normalized;
                if (smoothedFacing.sqrMagnitude < 0.001f) smoothedFacing = targetFace;
                else smoothedFacing = Vector2.Lerp(smoothedFacing, targetFace, 1f - Mathf.Exp(-4.6f * dt)).normalized;

                float targetHeading = Mathf.Atan2(smoothedFacing.x, smoothedFacing.y) * Mathf.Rad2Deg;
                float turnRate = mob != null ? mob.turnRate : fallback.turnRate;
                float turnAccel = Mathf.Max(20f, turnRate * 2.9f);
                float error = Mathf.DeltaAngle(Heading, targetHeading);
                float desiredRate = Mathf.Clamp(error * 3.6f, -turnRate, turnRate);
                float brakeLimit = Mathf.Sqrt(2f * turnAccel * Mathf.Abs(error));
                if (Mathf.Abs(desiredRate) > brakeLimit)
                    desiredRate = brakeLimit * Mathf.Sign(error);
                angularVelocity = Mathf.MoveTowards(angularVelocity, desiredRate, turnAccel * dt);
                Heading = Mathf.Repeat(Heading + angularVelocity * dt, 360f);
            }

            float altDelta = targetAltitude - Altitude;
            float desiredAltVel = Mathf.Clamp(altDelta * 1.15f, -.8f, .8f);
            altitudeVelocity = Mathf.MoveTowards(altitudeVelocity, desiredAltVel, 1.35f * dt);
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
