using UnityEngine;

namespace SpaceMMO
{
    internal sealed class ProjectileView
    {
        private readonly Transform shell;
        private readonly RailgunConfig[] railguns;
        private readonly Transform[] railShells;
        private readonly float[] railAges;
        private readonly int[] lastShots;
        private int displayedShot;
        private float shellAge;

        public ProjectileView(Transform parent, Transform shell, Material incomingMaterial, RailgunConfig[] railguns,
            int count)
        {
            this.shell = shell;
            this.railguns = railguns;
            railShells = new Transform[railguns.Length + count];
            railAges = new float[railShells.Length];
            lastShots = new int[railShells.Length];
            for (int i = 0; i < railShells.Length; i++)
            {
                railShells[i] = Object.Instantiate(shell, parent);
                if (i >= railguns.Length)
                    railShells[i].GetComponent<Renderer>().sharedMaterial = incomingMaterial;
            }
        }

        public void Draw(in FlightSnapshot state, Vector3 position)
        {
            UpdateShell(state, position.y);
            for (int i = 0; i < railShells.Length; i++)
            {
                var rail = state.Rails[i];
                float age = lastShots[i] == rail.Sequence ? Mathf.Max(rail.Age, railAges[i] + Time.deltaTime) : rail.Age;
                lastShots[i] = rail.Sequence;
                railAges[i] = age;
                bool incoming = i >= railguns.Length;
                float travel = incoming ? rail.Travel : railguns[i] != null ? railguns[i].travel : 0;
                bool visible = rail.Sequence > 0 && age < travel;
                var projectile = railShells[i];
                projectile.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                float progress = age / travel;
                if (incoming && rail.Target != 0)
                    rail.End = new Vector2(position.x, position.z);
                Vector2 point = Vector2.Lerp(rail.Origin, rail.End, progress);
                Vector2 direction = rail.End - rail.Origin;
                float y = Mathf.Lerp(position.y + .4f, .25f, incoming ? 1f - progress : progress);
                projectile.SetPositionAndRotation(new Vector3(point.x, y, point.y),
                    Quaternion.Euler(0, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 0));
            }
        }

        private void UpdateShell(in FlightSnapshot state, float shipY)
        {
            if (displayedShot != state.ShotId)
            {
                displayedShot = state.ShotId;
                shellAge = state.ShotAge;
            }
            else
                shellAge = Mathf.Max(state.ShotAge, shellAge + Time.deltaTime);

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime;
            shell.gameObject.SetActive(visible);
            if (!visible)
                return;
            float progress = shellAge / state.ShotFlightTime;
            Vector2 point = Vector2.Lerp(state.ShotOrigin, state.ShotEnd, progress);
            Vector2 direction = state.ShotEnd - state.ShotOrigin;
            shell.SetPositionAndRotation(new Vector3(point.x, Mathf.Lerp(shipY + .6f, 0.25f, progress), point.y),
                Quaternion.Euler(0, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 0));
        }

    }
}
