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
                bool visible = rail.Sequence > 0 && age < travel && travel > .001f;
                var projectile = railShells[i];
                projectile.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                float progress = age / travel;
                float startY, endY;
                if (incoming)
                {
                    int mobIndex = i - railguns.Length;
                    float mobY = mobIndex >= 0 && mobIndex < state.Contacts.Mobs.Length
                        ? state.Contacts.Mobs[mobIndex].Altitude : 0f;
                    if (rail.Target != 0)
                        rail.End = new Vector2(position.x, position.z);
                    startY = mobY + .15f;
                    endY = rail.Target != 0 ? position.y + .2f : position.y;
                }
                else
                {
                    int row = state.Contacts.Row(rail.Target);
                    startY = position.y + .2f;
                    endY = row > 0 ? state.Contacts.Mobs[row - 1].Altitude : position.y;
                }

                Vector3 start3D = new(rail.Origin.x, startY, rail.Origin.y);
                Vector3 end3D = new(rail.End.x, endY, rail.End.y);
                Vector3 delta = end3D - start3D;
                Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
                projectile.SetPositionAndRotation(Vector3.Lerp(start3D, end3D, progress), rot);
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

            bool visible = displayedShot != 0 && shellAge < state.ShotFlightTime && state.ShotFlightTime > .001f;
            shell.gameObject.SetActive(visible);
            if (!visible)
                return;
            float progress = shellAge / state.ShotFlightTime;
            Vector3 start3D = new(state.ShotOrigin.x, shipY + .6f, state.ShotOrigin.y);
            Vector3 end3D = new(state.ShotEnd.x, state.ShotEndY, state.ShotEnd.y);
            Vector3 delta = end3D - start3D;
            Quaternion rot = delta.sqrMagnitude > .0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
            shell.SetPositionAndRotation(Vector3.Lerp(start3D, end3D, progress), rot);
        }
    }
}
