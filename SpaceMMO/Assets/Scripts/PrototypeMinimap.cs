using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    public sealed class PrototypeMinimap : MonoBehaviour
    {
        [SerializeField] private RectTransform map;
        [SerializeField] private RectTransform shipMarker;
        [SerializeField] private RectTransform destinationMarker;
        [SerializeField] private RectTransform routeLine;
        [SerializeField] private TMP_Text controls;
        [SerializeField] private TMP_Text targetStatus;
        [SerializeField] private RectTransform droneMarker;
        [SerializeField] private Image droneIcon;
        [SerializeField] private RectTransform reserveDroneMarker;
        [SerializeField] private Image reserveDroneIcon;
        [SerializeField, Min(1f)] private float halfExtent = 42f;

        internal float HalfExtent => halfExtent;

        internal void Layout(bool helm, bool sight)
        {
            map.anchorMin = map.anchorMax = helm ? Vector2.zero : Vector2.one;
            map.anchoredPosition = helm ? new Vector2(118, 118) : new Vector2(-122, sight ? -122 : -318);
            var panel = (RectTransform)targetStatus.transform.parent;
            panel.anchorMin = panel.anchorMax = helm ? Vector2.up : Vector2.right;
            panel.pivot = helm ? Vector2.zero : Vector2.one;
            panel.anchoredPosition = new Vector2(0, helm ? 6 : -6);
        }

        public void SetMapVisible(bool visible) => map.gameObject.SetActive(visible);

        public void SetControls(string message) => controls.text = message;

        internal byte DroneAt(Vector2 screenPoint)
        {
            bool first = RectTransformUtility.RectangleContainsScreenPoint(droneMarker, screenPoint);
            bool second = RectTransformUtility.RectangleContainsScreenPoint(reserveDroneMarker, screenPoint);
            if (!first)
                return second ? (byte)2 : (byte)0;
            if (!second)
                return 1;
            return (screenPoint - (Vector2)droneMarker.position).sqrMagnitude <=
                (screenPoint - (Vector2)reserveDroneMarker.position).sqrMagnitude ? (byte)1 : (byte)2;
        }

        internal void ShowTarget(Vector2 shipPosition, Vector2 dronePosition, Vector2 reservePosition, FlightSnapshot state,
            bool gunning, float gunRange)
        {
            droneMarker.gameObject.SetActive(state.DroneHealth > 0);
            if (state.DroneHealth <= 0)
            {
                targetStatus.SetText("Drone destroyed  |  Waiting for next target");
                return;
            }
            droneMarker.anchoredPosition = ToMapPoint(dronePosition);
            reserveDroneMarker.anchoredPosition = ToMapPoint(reservePosition);
            byte target = gunning ? state.WeaponTarget : state.PilotTarget;
            bool selected = target != 0;
            Color idle = new Color(1f, 0.43f, 0.22f);
            droneIcon.color = target == 1 ? Color.yellow : idle;
            reserveDroneIcon.color = target == 2 ? Color.yellow : idle;
            float distance = Vector2.Distance(shipPosition, target == 2 ? reservePosition : dronePosition);
            int health = target == 2 ? state.ReserveDroneHealth : state.DroneHealth;
            if (gunning)
            {
                string status = !state.AutoFire ? "Aim ahead of the drone  |  Tab to lock a target"
                    : !selected ? "Auto-fire  |  Tab or click to lock"
                    : !state.AutoFire ? "Drone {0:0} m  |  HP {1:0}  |  Space: auto-fire"
                    : distance > gunRange ? "Drone {0:0} m  |  HP {1:0}  |  Out of range"
                    : "Drone {0:0} m  |  HP {1:0}  |  Destroyed {2:0}";
                targetStatus.SetText(status, distance, health, state.DronesDestroyed);
                return;
            }
            if (!selected)
                targetStatus.SetText("Drone {0:0} m  |  Tab or click to lock", distance);
            else if (state.OrbitActive)
                targetStatus.SetText("Orbit {0:0} / {1:0} m  |  O Stop  |  1/2/3 Range", distance, state.OrbitDistance);
            else
                targetStatus.SetText("Locked {0:0} m  |  1/2/3 Start orbit", distance);
        }

        public bool TryGetWorldPoint(Vector2 screenPoint, out Vector2 worldPoint)
        {
            worldPoint = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(map, screenPoint, null, out Vector2 point)
                || !map.rect.Contains(point))
                return false;

            worldPoint = 2f * halfExtent * (point / map.rect.size);
            return true;
        }

        public void ShowRoute(Vector2 position, Vector2? destination)
        {
            shipMarker.anchoredPosition = ToMapPoint(position);
            bool visible = destination.HasValue;
            destinationMarker.gameObject.SetActive(visible);
            routeLine.gameObject.SetActive(visible);
            if (!visible)
                return;

            destinationMarker.anchoredPosition = ToMapPoint(destination.Value);
            Vector2 start = shipMarker.anchoredPosition;
            Vector2 offset = destinationMarker.anchoredPosition - start;
            routeLine.anchoredPosition = start + offset * 0.5f;
            routeLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, offset.magnitude);
            routeLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
        }

        private Vector2 ToMapPoint(Vector2 point) => new Vector2(
            Mathf.Clamp(point.x / halfExtent, -1f, 1f) * (map.rect.width * 0.5f),
            Mathf.Clamp(point.y / halfExtent, -1f, 1f) * (map.rect.height * 0.5f));
    }
}
