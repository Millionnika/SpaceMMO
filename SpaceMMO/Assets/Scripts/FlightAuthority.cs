using UnityEngine;

namespace SpaceMMO
{
    internal sealed class FlightAuthority
    {
        internal const ulong NoPilot = ulong.MaxValue;

        private readonly Vector2 console;
        private readonly float rangeSquared;
        private readonly float sectorHalfExtent;
        private PilotCommand manual;
        private float commandAge;

        public readonly ShipSimulation Ship;
        public ulong Pilot { get; private set; } = NoPilot;

        public FlightAuthority(ShipSimulation ship, Vector2 console, float consoleRange, float sectorHalfExtent)
        {
            Ship = ship;
            this.console = console;
            rangeSquared = consoleRange * consoleRange;
            this.sectorHalfExtent = sectorHalfExtent;
        }

        public void ClaimSeat(ulong player, Vector2 position)
        {
            if (Pilot == NoPilot && (position - console).sqrMagnitude <= rangeSquared)
                Pilot = player;
        }

        public void Release(ulong player)
        {
            if (Pilot != player)
                return;

            Pilot = NoPilot;
            manual = default;
        }

        public void SetManual(ulong player, PilotCommand command)
        {
            if (Pilot != player)
                return;

            manual = command;
            commandAge = 0f;
        }

        public void SetDestination(ulong player, Vector2 destination)
        {
            if (Pilot == player && Mathf.Abs(destination.x) <= sectorHalfExtent &&
                Mathf.Abs(destination.y) <= sectorHalfExtent)
                Ship.SetDestination(destination);
        }

        public void ResumeRoute(ulong player)
        {
            if (Pilot == player)
                Ship.ResumeRoute();
        }

        public void Step(float deltaTime)
        {
            commandAge += deltaTime;
            Ship.Step(commandAge < 0.3f ? manual : default, Pilot != NoPilot, deltaTime);
        }
    }

    internal struct FlightSnapshot
    {
        public Vector2 Position;
        public float Heading;
        public Vector2 Destination;
        public bool HasDestination;
        public bool RouteActive;
        public ulong Pilot;
    }
}
