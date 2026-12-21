using UnityEngine;

namespace SpaceMMO
{
    [System.Serializable]
    internal sealed class MobMotion
    {
        [Min(0)] public float speed = 4;
        [Min(0)] public float acceleration = 5;
        [Min(0)] public float turnRate = 140;
        [Min(0)] public float pursuitRange = 45;
        [Min(0)] public float preferredRange = 10;
        public MobTactic tactic = MobTactic.Orbit;
    }

    internal struct MobState
    {
        public uint Id;
        public Vector2 Position, Lead;
        public float ArrivalLeft;
        public float Heading;
        public float Altitude;
        public int Armor, Shield;
    }

    internal readonly struct SectorContacts
    {
        public readonly MobState[] Mobs;
        public SectorContacts(MobState[] mobs) => Mobs = mobs;
        public uint At(int row) => row > 0 && row <= Mobs.Length ? Mobs[row - 1].Id : 0;
        public int Row(uint id)
        {
            if (id != 0)
                for (int i = 0; i < Mobs.Length; i++)
                    if (Mobs[i].Id == id) return (i + 1);
            return 0;
        }
    }

    // Snapshot the displayed IDs independently of the network's reusable receive buffer.
    internal sealed class SectorContactsView
    {
        private readonly uint[] displayed;
        private readonly int[] sorted;
        private readonly float[] distances;
        public int Count { get; private set; }
        public SectorContactsView(int capacity)
        {
            displayed = new uint[capacity];
            sorted = new int[capacity];
            distances = new float[capacity];
        }

        public uint At(int row) => row == 0 ? 0 : displayed[row - 1];
        public int RowAt(int order) => sorted[order];

        public void Update(in FlightSnapshot state)
        {
            Count = 0;
            var mobs = state.Contacts.Mobs;
            for (int i = 0; i < mobs.Length; i++)
            {
                float distance = (mobs[i].Position - state.Position).sqrMagnitude;
                displayed[i] = distance <= state.SensorRange * state.SensorRange ? mobs[i].Id : 0;
                if (displayed[i] == 0) continue;
                int j = Count++;
                while (j > 0 && distances[j - 1] > distance)
                {
                    distances[j] = distances[j - 1];
                    sorted[j] = sorted[j - 1];
                    j--;
                }
                distances[j] = distance;
                sorted[j] = (i + 1);
            }
        }

        public uint Next(uint selected)
        {
            if (Count == 0) return 0;
            for (int i = 0; i < Count; i++)
                if (At(sorted[i]) == selected) return At(sorted[(i + 1) % Count]);
            return At(sorted[0]);
        }

        public int Pick(Camera view, PatrolPresentation models, Vector2 cursor, float radius)
        {
            float best = radius * radius;
            int hit = 0;
            for (int i = 0; i < Count; i++)
            {
                int row = sorted[i];
                Vector3 p = view.WorldToScreenPoint(models.Model(row - 1).position);
                float error = ((Vector2)p - cursor).sqrMagnitude;
                if (p.z <= 0 || error >= best) continue;
                best = error;
                hit = row;
            }
            return hit;
        }
    }
}
