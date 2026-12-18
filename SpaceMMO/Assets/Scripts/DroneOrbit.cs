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
        }

        public float Radius(byte preset) => radii[preset];

        public Vector2 PredictPosition(float seconds)
        {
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
            angle = AngleAt(seconds);
            float sine = Mathf.Sin(angle);
            float cosine = Mathf.Cos(angle);
            Position = center + new Vector2(path.x * cosine, path.y * sine);
            velocity = new Vector2(-path.x * sine, path.y * cosine) * angularSpeed;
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
