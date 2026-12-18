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
        [SerializeField] private Image shipShield;
        [SerializeField] private Image shipArmor;
        [SerializeField] private TMP_Text defenseText;
        private int lastRespawns;
        private float respawnNoticeUntil;
        private int lastShield = -1;
        private int lastArmor = -1;

        private TMP_Text loot;
        private byte[] trackedSlots;
        private int credits, gold, scrap, kills;
        private float hideLootAt;

        internal void ShowLoot(FlightSnapshot state, TMP_FontAsset font)
        {
            if (loot != null && loot.enabled && Time.unscaledTime >= hideLootAt)
                loot.enabled = false;
            if (trackedSlots == state.CargoSlots && state.DronesDestroyed > kills)
            {
                if (loot == null)
                {
                    loot = new GameObject("Loot notice", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                    var rect = loot.rectTransform;
                    rect.SetParent(defenseText.canvas.rootCanvas.transform, false);
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, .78f);
                    rect.sizeDelta = new Vector2(520, 42);
                    rect.anchoredPosition = Vector2.zero;
                    loot.font = font;
                    loot.fontSize = 17;
                    loot.alignment = TextAlignmentOptions.Center;
                    loot.raycastTarget = false;
                }
                string text = $"<color=#56E4DF>+{state.Credits - credits} кр.</color>";
                if (state.Gold > gold) text += $"    <color=#FFCE71>+{state.Gold - gold} золота</color>";
                if (state.Scrap > scrap) text += $"    Лом +{state.Scrap - scrap}";
                if (state.Scrap - scrap < state.DronesDestroyed - kills)
                    text += "    <color=#FF9966>Трюм полон</color>";
                loot.text = text;
                loot.enabled = true;
                hideLootAt = Time.unscaledTime + 2.5f;
            }
            trackedSlots = state.CargoSlots;
            credits = state.Credits;
            gold = state.Gold;
            scrap = state.Scrap;
            kills = state.DronesDestroyed;
        }

        private int lastMaxShield;

        internal void ShowDefense(FlightSnapshot state, DefenseConfig config)
        {
            if (state.Respawns != lastRespawns)
            {
                lastRespawns = state.Respawns;
                respawnNoticeUntil = Time.unscaledTime + 2f;
                defenseText.SetText("SHIP RESPAWNED");
                lastShield = -1;
            }
            if (lastShield == state.ShipShield && lastArmor == state.ShipArmor && lastMaxShield == state.MaxShipShield)
                return;
            lastShield = state.ShipShield;
            lastArmor = state.ShipArmor;
            lastMaxShield = state.MaxShipShield;
            shipShield.fillAmount = lastMaxShield > 0 ? (float)lastShield / lastMaxShield : 0f;
            shipArmor.fillAmount = (float)lastArmor / config.armor;
            if (Time.unscaledTime < respawnNoticeUntil)
            {
                lastShield = -1;
                return;
            }
            defenseText.SetText("SHIELD  {0}      ARMOR  {1}", lastShield, lastArmor);
        }
        [SerializeField] private TMP_Text targetStatus;
        [SerializeField] private RectTransform droneMarker;
        [SerializeField] private Image droneIcon;
        [SerializeField] private RectTransform reserveDroneMarker;
        [SerializeField] private Image reserveDroneIcon;
        [SerializeField, Min(1f)] private float halfExtent = 42f;

        private Vector2 center, berth;
        private float dockRadius;
        private RectTransform port;
        private TMP_Text portLabel;

        internal void SetPort(Vector2 position, TMP_FontAsset font, float radius)
        {
            berth = position;
            dockRadius = radius;
            port = new GameObject("Port", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            port.SetParent(map, false);
            port.sizeDelta = new Vector2(14, 14);
            port.GetComponent<Image>().color = new Color(1f, .73f, .23f);
            var core = new GameObject("Core", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            core.transform.SetParent(port, false);
            core.rectTransform.sizeDelta = new Vector2(8, 8);
            core.color = new Color(.07f, .12f, .17f);
            for (int i = 0; i < queued.Length; i++)
            {
                var label = new GameObject("Waypoint", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                label.rectTransform.SetParent(map, false);
                label.rectTransform.sizeDelta = new Vector2(18, 16);
                label.font = font;
                label.fontSize = 12;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.cyan;
                label.raycastTarget = false;
                label.text = (i + 2).ToString();
                queued[i] = label.rectTransform;
                label.gameObject.SetActive(false);
            }
            shipMarker.SetAsLastSibling();
            portLabel = new GameObject("Port distance", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            portLabel.transform.SetParent(map, false);
            portLabel.rectTransform.anchorMin = portLabel.rectTransform.anchorMax = new Vector2(.5f, 0);
            portLabel.rectTransform.anchoredPosition = new Vector2(0, 10);
            portLabel.rectTransform.sizeDelta = new Vector2(190, 18);
            portLabel.font = font;
            portLabel.fontSize = 12;
            portLabel.alignment = TextAlignmentOptions.Center;
            portLabel.color = port.GetComponent<Image>().color;
            zoomLabel = Instantiate(portLabel, map);
            zoomLabel.name = "Map zoom";
            zoomLabel.rectTransform.anchorMin = zoomLabel.rectTransform.anchorMax = Vector2.up;
            zoomLabel.rectTransform.anchoredPosition = new Vector2(26, -11);
            zoomLabel.rectTransform.sizeDelta = new Vector2(48, 18);
            zoomLabel.color = Color.white;
            zoomLabel.raycastTarget = false;
            UpdateScale();
        }

        private int zoomStep;
        private TMP_Text zoomLabel;
        private float viewRadius;
        private readonly RectTransform[] queued = new RectTransform[ShipSimulation.MaxWaypoints - 1];

        internal void Zoom(Vector2 cursor, float wheel)
        {
            if (wheel == 0f || !map.gameObject.activeInHierarchy ||
                !RectTransformUtility.RectangleContainsScreenPoint(map, cursor)) return;

            int next = Mathf.Clamp(zoomStep + (wheel > 0f ? 1 : -1), -4, 4);
            if (next == zoomStep) return;
            zoomStep = next;
            UpdateScale();
        }

        private void UpdateScale()
        {
            float zoom = Mathf.Pow(2f, zoomStep / 4f);
            viewRadius = halfExtent / zoom;
            zoomLabel.SetText("{0:2}x", zoom);
        }

        internal void ShowQueue(FlightSnapshot state, bool visible)
        {
            for (int i = 0; i < queued.Length; i++)
            {
                var marker = queued[i];
                bool show = visible && i + 1 < state.WaypointCount;
                if (show)
                {
                    Vector2 point = state.Waypoints[i + 1];
                    Vector2 delta = point - center;
                    show = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) <= viewRadius;
                    if (show) marker.anchoredPosition = ToMapPoint(point);
                }
                if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
            }
        }

        internal void Layout(bool helm, bool sight)
        {
            map.anchorMin = map.anchorMax = helm ? Vector2.zero : Vector2.one;
            map.anchoredPosition = helm ? new Vector2(118, 118) : new Vector2(-122, sight ? -182 : -368);
            var panel = (RectTransform)targetStatus.transform.parent;
            panel.anchorMin = panel.anchorMax = helm ? Vector2.up : Vector2.right;
            panel.pivot = helm ? Vector2.zero : Vector2.one;
            panel.anchoredPosition = new Vector2(0, helm ? 6 : -6);
        }

        public void SetMapVisible(bool visible) => map.gameObject.SetActive(visible);

        private RectTransform[] firstPatrolMarkers, secondPatrolMarkers;
        private Image[] firstPatrolIcons, secondPatrolIcons;
        private int currentPatrol;

        internal void InitializePatrolMarkers(int count)
        {
            firstPatrolMarkers = new RectTransform[count];
            secondPatrolMarkers = new RectTransform[count];
            firstPatrolIcons = new Image[count];
            secondPatrolIcons = new Image[count];
            for (int i = 0; i < count; i++)
            {
                firstPatrolMarkers[i] = i == 0 ? droneMarker : Instantiate(droneMarker, map, false);
                secondPatrolMarkers[i] = i == 0 ? reserveDroneMarker : Instantiate(reserveDroneMarker, map, false);
                firstPatrolIcons[i] = i == 0 ? droneIcon : firstPatrolMarkers[i].GetComponentInChildren<Image>(true);
                secondPatrolIcons[i] = i == 0 ? reserveDroneIcon : secondPatrolMarkers[i].GetComponentInChildren<Image>(true);
            }
            shipMarker.SetAsLastSibling();
        }

        internal void ShowPatrolMarkers(PatrolPresentation patrols, FlightSnapshot state, bool gunning)
        {
            currentPatrol = state.Patrol;
            byte selected = gunning ? state.WeaponTarget : state.PilotTarget;
            for (int i = 0; i < patrols.Count; i++)
            {
                DrawPatrolMarker(firstPatrolMarkers[i], firstPatrolIcons[i], patrols.First(i),
                    i == currentPatrol && selected == 1);
                DrawPatrolMarker(secondPatrolMarkers[i], secondPatrolIcons[i], patrols.Second(i),
                    i == currentPatrol && selected == 2);
            }
        }

        private void DrawPatrolMarker(RectTransform marker, Image icon, Transform drone, bool selected)
        {
            Vector3 position = drone.position;
            Vector2 normalized = (new Vector2(position.x, position.z) - center) / viewRadius;
            float edge = Mathf.Max(Mathf.Abs(normalized.x), Mathf.Abs(normalized.y));
            bool visible = drone.gameObject.activeSelf && edge < 1f;
            if (marker.gameObject.activeSelf != visible) marker.gameObject.SetActive(visible);
            if (!visible) return;

            marker.anchoredPosition = normalized * (map.rect.size * .5f - Vector2.one * 8f);
            Color color = selected ? Color.yellow : new Color(1f, .43f, .22f);
            color.a = Mathf.Clamp01((1f - edge) * 10f);
            icon.color = color;
        }

        internal byte DroneAt(Vector2 screenPoint)
        {
            var firstMarker = firstPatrolMarkers[currentPatrol];
            var secondMarker = secondPatrolMarkers[currentPatrol];
            bool first = firstMarker.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(firstMarker, screenPoint);
            bool second = secondMarker.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(secondMarker, screenPoint);
            if (!first) return second ? (byte)2 : (byte)0;
            if (!second) return 1;
            return (screenPoint - (Vector2)firstMarker.position).sqrMagnitude <=
                (screenPoint - (Vector2)secondMarker.position).sqrMagnitude ? (byte)1 : (byte)2;
        }

        internal void ShowTarget(Vector2 shipPosition, Vector2 dronePosition, Vector2 reservePosition, FlightSnapshot state,
            bool gunning, float gunRange)
        {
            center = shipPosition;
            port.anchoredPosition = ToMapPoint(berth);
            portLabel.SetText(state.Docked ? "ВЕРФЬ   /   СТЫКОВКА" : state.Protected ? "БЕЗОПАСНАЯ ЗОНА" : "ВЕРФЬ   /   {0:0} км", Vector2.Distance(center, berth));
            if (state.DroneHealth <= 0 && state.ReserveDroneHealth <= 0)
            {
                targetStatus.SetText("Drone destroyed  |  Waiting for next target");
                return;
            }
            byte target = gunning ? state.WeaponTarget : state.PilotTarget;
            bool selected = target != 0;
            bool useReserve = target == 2 || (target == 0 && state.DroneHealth <= 0);
            float distance = Vector2.Distance(shipPosition, useReserve ? reservePosition : dronePosition);
            int armor = target == 2 ? state.ReserveDroneHealth : state.DroneHealth;
            int shield = target == 2 ? state.ReserveDroneShield : state.DroneShield;
            if (gunning)
            {
                string status = !selected ? "Tab or click to lock"
                    : distance > gunRange ? "Out of range  |  Shield {1}  Armor {2}"
                    : "Drone {0:0} км  |  Shield {1}  Armor {2}";
                targetStatus.SetText(status, distance, shield, armor);
                return;
            }
            if (!selected)
                targetStatus.SetText("Drone {0:0} км  |  Tab or click to lock", distance);
            else if (state.OrbitActive)
                targetStatus.SetText("Orbit {0:0} / {1:0} км  |  O Stop  |  1/2/3 Range", distance, state.OrbitDistance);
            else
                targetStatus.SetText("Locked {0:0} км  |  1/2/3 Start orbit", distance);
        }

        public bool TryGetWorldPoint(Vector2 screenPoint, out Vector2 worldPoint)
        {
            worldPoint = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(map, screenPoint, null, out Vector2 point)
                || !map.rect.Contains(point))
                return false;

            worldPoint = center + 2f * viewRadius * (point / map.rect.size);
            if (RectTransformUtility.RectangleContainsScreenPoint(port, screenPoint))
            {
                worldPoint = Vector2.MoveTowards(berth, center, dockRadius * .8f);
            }
            return true;
        }

        public void ShowRoute(Vector2 position, Vector2? destination)
        {
            center = position;
            shipMarker.anchoredPosition = Vector2.zero;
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

        private Vector2 ToMapPoint(Vector2 point)
        {
            Vector2 normalized = (point - center) / viewRadius;
            Vector2 pixels = normalized * map.rect.size * .5f;
            Vector2 limit = map.rect.size * .5f - Vector2.one * 8;
            return pixels / Mathf.Max(1f, Mathf.Max(Mathf.Abs(pixels.x) / limit.x, Mathf.Abs(pixels.y) / limit.y));
        }
    }
}
