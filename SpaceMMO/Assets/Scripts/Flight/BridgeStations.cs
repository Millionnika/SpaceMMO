using UnityEngine;

namespace SpaceMMO
{
    internal sealed class BridgeStations
    {
        private readonly Transform console, gunConsole, captainConsole, player;
        private readonly float consoleRange;

        public BridgeStations(Transform player, Transform helm, Transform gun, Transform captain, float range)
        {
            this.player = player;
            console = helm;
            gunConsole = gun;
            captainConsole = captain;
            consoleRange = range;
        }

        public void Interact(PrototypeNetwork network, bool seated)
        {
            if (seated)
            {
                network.RequestSeat(true);
                return;
            }

            var near = NearestStation();
            if (!near) return;
            if (near == captainConsole) network.RequestCaptain();
            else if (near == gunConsole) network.RequestGun();
            else network.RequestSeat(false);
        }

        public string Prompt(bool seated)
        {
            if (seated) return null;
            var near = NearestStation();
            if (near == null) return null;
            if (near == captainConsole) return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять мостик капитана";
            if (near == gunConsole) return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять пульт орудий";
            return "Нажмите  <color=#63ECD7>[E]</color>, чтобы занять штурвал";
        }

        private Transform NearestStation()
        {
            Vector3 position = player.transform.position;
            float helmDistance = console != null ? (position - console.position).sqrMagnitude : float.PositiveInfinity;
            float gunDistance = gunConsole != null ? (position - gunConsole.position).sqrMagnitude : float.PositiveInfinity;
            float captainDistance = captainConsole != null ? (position - captainConsole.position).sqrMagnitude : float.PositiveInfinity;
            float nearest = Mathf.Min(Mathf.Min(helmDistance, gunDistance), captainDistance);
            if (nearest > consoleRange * consoleRange)
                return null;
            if (nearest == captainDistance) return captainConsole;
            return helmDistance <= gunDistance ? console : gunConsole;
        }

        public static void UpdateCrew(PrototypeNetwork network, Transform otherCrew, float blend)
        {
            bool visible = network.HasOther;
            bool justJoined = visible && !otherCrew.gameObject.activeSelf;
            otherCrew.gameObject.SetActive(visible);
            if (!visible)
                return;
            Vector2 point = network.OtherPosition;
            Vector3 position = new Vector3(point.x, 0f, point.y);
            Quaternion rotation = Quaternion.Euler(0f, network.OtherHeading, 0f);
            otherCrew.SetLocalPositionAndRotation(
                Vector3.Lerp(otherCrew.localPosition, position, justJoined ? 1f : blend),
                Quaternion.Slerp(otherCrew.localRotation, rotation, blend));
        }
    }
}
