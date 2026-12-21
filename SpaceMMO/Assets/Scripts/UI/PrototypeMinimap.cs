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
        private int credits, gold, scrap, kills, xp;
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
                if (state.CargoUsed > scrap) text += $"    Груз +{state.CargoUsed - scrap}";
                if (state.Experience > xp) text += $"    Опыт +{state.Experience-xp}";
                if (state.Missed > 0)
                    text += $"    <color=#FF9966>Не вошло: {state.Missed}</color>";
                loot.text = text;
                loot.enabled = true;
                hideLootAt = Time.unscaledTime + 2.5f;
            }
            trackedSlots = state.CargoSlots;
            credits = state.Credits;
            gold = state.Gold;
            xp = state.Experience;
            scrap = state.CargoUsed;
            kills = state.DronesDestroyed;
        }

        private int lastMaxShield;
        private int lastSpeedDec = -1, lastAltDec = -999;
        private string lastPortText = string.Empty, lastTargetText = string.Empty;
        private RectTransform defenseBox;
        private TMP_Text telemetryText;

        internal void ConfigureCompactEveHud(TMP_FontAsset font)
        {
            if (defenseBox != null) return;
            defenseBox = (RectTransform)shipShield.transform.parent;
            defenseBox.anchorMin = defenseBox.anchorMax = new Vector2(.5f, 0f);
            defenseBox.pivot = new Vector2(.5f, .5f);
            defenseBox.anchoredPosition = new Vector2(-148f, 68f);
            defenseBox.sizeDelta = new Vector2(228f, 84f);
            var bg = defenseBox.GetComponent<Image>();
            if (bg) bg.color = EveUi.PanelBg;
            EveUi.AddBorder(defenseBox, EveUi.BorderIdle, 1.5f);

            var existingHdr = defenseBox.Find("Header");
            if (existingHdr == null)
            {
                var hdr = EveUi.Box(defenseBox, "Header", new Vector2(0f, 33f), new Vector2(228f, 18f), EveUi.HeaderBg);
                EveUi.Text(hdr.transform, font, "СОСТОЯНИЕ КОРАБЛЯ", new Vector2(8f, 0f), new Vector2(212f, 16f), 11f, Color.white, TextAlignmentOptions.Left);
            }

            defenseText.rectTransform.anchoredPosition = new Vector2(0f, 17f);
            defenseText.rectTransform.sizeDelta = new Vector2(212f, 16f);
            defenseText.fontSize = 11f;

            void PlaceBar(Image bar, float y, bool isTrack)
            {
                var rt = bar.rectTransform;
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(208f, 9f);
                if (isTrack)
                {
                    bar.color = new Color(.06f, .11f, .16f, .96f);
                    EveUi.AddBorder(rt, new Color(.16f, .36f, .48f, .8f), 1f);
                }
            }
            var shieldTrack = defenseBox.Find("Shield Track")?.GetComponent<Image>();
            var armorTrack = defenseBox.Find("Armor Track")?.GetComponent<Image>();
            if (shieldTrack) PlaceBar(shieldTrack, 3f, true);
            PlaceBar(shipShield, 3f, false);
            shipShield.color = new Color32(56, 212, 255, 255);
            if (armorTrack) PlaceBar(armorTrack, -10f, true);
            PlaceBar(shipArmor, -10f, false);
            shipArmor.color = new Color32(255, 162, 68, 255);

            telemetryText = defenseBox.Find("Telemetry")?.GetComponent<TMP_Text>()
                ?? EveUi.Text(defenseBox, font, "СКР 0.0 км/с   ·   ВЫС +0.0 км", new Vector2(0f, -28f), new Vector2(212f, 16f), 11f, EveUi.Accent);
            telemetryText.name = "Telemetry";
            telemetryText.rectTransform.anchoredPosition = new Vector2(0f, -28f);

            // Компактная миникарта в левом верхнем углу, как в EVE.
            map.sizeDelta = new Vector2(158f, 158f);
            var mapBg = map.GetComponent<Image>();
            if (mapBg) mapBg.color = EveUi.PanelBg;
            var statusPanel = (RectTransform)targetStatus.transform.parent;
            statusPanel.anchorMin = statusPanel.anchorMax = new Vector2(.5f, 0f);
            statusPanel.anchoredPosition = new Vector2(127f, 114f);
            statusPanel.sizeDelta = new Vector2(276f, 22f);
            var statusBg = statusPanel.GetComponent<Image>();
            if (statusBg) statusBg.color = EveUi.PanelBg;
            EveUi.AddBorder(statusPanel, EveUi.BorderIdle, 1.2f);
            targetStatus.fontSize = 11.5f;
        }

        internal void ShowDefense(FlightSnapshot state, DefenseConfig config)
        {
            if (state.Respawns != lastRespawns)
            {
                lastRespawns = state.Respawns;
                respawnNoticeUntil = Time.unscaledTime + 2f;
                defenseText.SetText("КОРАБЛЬ ВОССТАНОВЛЕН");
                lastShield = -1;
            }
            if (telemetryText != null)
            {
                int sp = Mathf.RoundToInt(state.Speed * 10f);
                int alt = Mathf.RoundToInt(state.Altitude * 10f);
                if (sp != lastSpeedDec || alt != lastAltDec)
                {
                    lastSpeedDec = sp;
                    lastAltDec = alt;
                    telemetryText.text = $"СКР {state.Speed:0.0} км/с   ·   ВЫС {(state.Altitude >= 0f ? "+" : "")}{state.Altitude:0.0} км";
                }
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
            defenseText.SetText("ЩИТ  {0}      БРОНЯ  {1}", lastShield, lastArmor);
        }
        [SerializeField] private TMP_Text targetStatus;
        [SerializeField] private RectTransform droneMarker;
        [SerializeField] private Image droneIcon;
        [SerializeField] private RectTransform reserveDroneMarker;
        [SerializeField] private Image reserveDroneIcon;
        [SerializeField, Min(1f)] private float halfExtent = 42f;

        private Vector2 center;
        private SectorPoint[] stations;
        private RectTransform[] ports;
        private TMP_Text portLabel;

        internal void SetPort(SectorDefinition sector, TMP_FontAsset font)
        {
            stations = sector.points.FindAll(p => p.IsDock).ToArray();
            ports = new RectTransform[Mathf.Max(1,stations.Length)];
            var port = ports[0] = new GameObject("Port", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            port.SetParent(map, false);
            port.sizeDelta = new Vector2(14, 14);
            port.GetComponent<Image>().color = new Color(1f, .73f, .23f);
            var core = new GameObject("Core", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            core.transform.SetParent(port, false);
            core.rectTransform.sizeDelta = new Vector2(8, 8);
            if (stations.Length == 0) port.gameObject.SetActive(false);
            core.color = new Color(.07f, .12f, .17f);
            for (int i = 1; i < stations.Length; i++) ports[i] = Instantiate(port, map);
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
            portLabel.rectTransform.anchoredPosition = new Vector2(0, 8);
            portLabel.rectTransform.sizeDelta = new Vector2(150, 16);
            portLabel.font = font;
            portLabel.fontSize = 11;
            portLabel.alignment = TextAlignmentOptions.Center;
            portLabel.color = port.GetComponent<Image>().color;
            zoomLabel = Instantiate(portLabel, map);
            zoomLabel.name = "Map zoom";
            zoomLabel.rectTransform.anchorMin = zoomLabel.rectTransform.anchorMax = Vector2.up;
            zoomLabel.rectTransform.anchoredPosition = new Vector2(24, -10);
            zoomLabel.rectTransform.sizeDelta = new Vector2(44, 16);
            zoomLabel.color = Color.white;
            zoomLabel.raycastTarget = false;
            UpdateScale();
            EnsureCrispGrid();
        }

        private float lastCanvasScale = -1f;
        private readonly System.Collections.Generic.List<RectTransform> gridBars = new();
        private readonly System.Collections.Generic.List<bool> gridVertical = new();

        private void EnsureCrispGrid()
        {
            var canvas = map.GetComponentInParent<Canvas>();
            float scale = canvas ? Mathf.Max(canvas.scaleFactor, .25f) : 1f;
            if (gridBars.Count == 0)
            {
                float[] ratios = { 1f / 6f, 2f / 6f, 3f / 6f, 4f / 6f, 5f / 6f };
                int vIdx = 0, hIdx = 0;
                for (int i = 0; i < map.childCount; i++)
                {
                    var child = map.GetChild(i) as RectTransform;
                    if (!child) continue;
                    if (child.name == "Grid Vertical" && vIdx < ratios.Length)
                    {
                        float r = ratios[vIdx++];
                        child.anchorMin = new Vector2(r, 0f);
                        child.anchorMax = new Vector2(r, 1f);
                        child.pivot = new Vector2(.5f, .5f);
                        child.anchoredPosition = Vector2.zero;
                        child.sizeDelta = new Vector2(2f, 0f);
                        gridBars.Add(child);
                        gridVertical.Add(true);
                    }
                    else if (child.name == "Grid Horizontal" && hIdx < ratios.Length)
                    {
                        float r = ratios[hIdx++];
                        child.anchorMin = new Vector2(0f, r);
                        child.anchorMax = new Vector2(1f, r);
                        child.pivot = new Vector2(.5f, .5f);
                        child.anchoredPosition = Vector2.zero;
                        child.sizeDelta = new Vector2(0f, 2f);
                        gridBars.Add(child);
                        gridVertical.Add(false);
                    }
                }
                AddBorder(Vector2.zero, new Vector2(0f, 1f), new Vector2(1f, 1f), false);
                AddBorder(Vector2.zero, new Vector2(0f, 0f), new Vector2(1f, 0f), false);
                AddBorder(Vector2.zero, new Vector2(0f, 0f), new Vector2(0f, 1f), true);
                AddBorder(Vector2.zero, new Vector2(1f, 0f), new Vector2(1f, 1f), true);
            }

            if (Mathf.Approximately(scale, lastCanvasScale)) return;
            lastCanvasScale = scale;
            // Гарантируем толщину >= 1.6 физического пикселя при любом разрешении экрана.
            float thickness = Mathf.Max(2f, 1.6f / scale);
            for (int i = 0; i < gridBars.Count; i++)
            {
                var bar = gridBars[i];
                bar.sizeDelta = gridVertical[i] ? new Vector2(thickness, 0f) : new Vector2(0f, thickness);
            }
        }

        private void AddBorder(Vector2 pos, Vector2 anchorMin, Vector2 anchorMax, bool vertical)
        {
            var go = new GameObject("Grid Border", typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(map, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = vertical ? new Vector2(2f, 0f) : new Vector2(0f, 2f);
            var img = go.GetComponent<Image>();
            img.color = new Color(.25f, .78f, .76f, .42f);
            img.raycastTarget = false;
            gridBars.Add(rect);
            gridVertical.Add(vertical);
        }

        internal float MaxViewRadius => halfExtent * 2f;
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
            EnsureCrispGrid();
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
            // Компактная миникарта всегда в левом верхнем углу, как в EVE.
            map.anchorMin = map.anchorMax = Vector2.up;
            map.anchoredPosition = new Vector2(91f, -91f);
            if (defenseBox != null)
                defenseBox.anchoredPosition = new Vector2(-148f, 68f);
            var panel = (RectTransform)targetStatus.transform.parent;
            panel.SetParent(map.parent, false);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0f);
            panel.pivot = new Vector2(.5f, .5f);
            if (sight)
            {
                panel.anchoredPosition = new Vector2(138f, 68f);
                panel.sizeDelta = new Vector2(268f, 28f);
            }
            else
            {
                panel.anchoredPosition = new Vector2(146f, 94f);
                panel.sizeDelta = new Vector2(310f, 22f);
            }
        }

        public void SetMapVisible(bool visible) => map.gameObject.SetActive(visible);

        private RectTransform[] firstPatrolMarkers, secondPatrolMarkers;
        private Image[] firstPatrolIcons, secondPatrolIcons;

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
            int selected = gunning ? state.WeaponTarget : state.PilotTarget;
            for (int i = 0; i < patrols.Count; i++)
            {
                DrawPatrolMarker(firstPatrolMarkers[i], firstPatrolIcons[i], patrols.First(i),
                    selected == i * 2 + 1);
                DrawPatrolMarker(secondPatrolMarkers[i], secondPatrolIcons[i], patrols.Second(i),
                    selected == i * 2 + 2);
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

        internal int DroneAt(Vector2 screenPoint)
        {
            float best = float.MaxValue;
            int hit = 0;
            for (int i = 0; i < firstPatrolMarkers.Length * 2; i++)
            {
                var marker = i % 2 == 0 ? firstPatrolMarkers[i / 2] : secondPatrolMarkers[i / 2];
                if (!marker.gameObject.activeInHierarchy ||
                    !RectTransformUtility.RectangleContainsScreenPoint(marker, screenPoint)) continue;
                float distance = (screenPoint - (Vector2)marker.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                hit = (i + 1);
            }
            return hit;
        }

        internal void ShowTarget(Vector2 shipPosition, in FlightSnapshot state, SectorContactsView contacts,
            bool gunning, float gunRange)
        {
            EnsureCrispGrid();
            center = shipPosition;
            float nearest = float.MaxValue;
            for (int i = 0; i < stations.Length; i++)
            {
                ports[i].anchoredPosition = ToMapPoint(stations[i].position);
                nearest = Mathf.Min(nearest, (center-stations[i].position).sqrMagnitude);
            }
            portLabel.enabled = stations.Length > 0 || state.Protected;
            string portTxt = state.Docked ? "ВЕРФЬ · ДОК" : state.Protected ? "БЕЗОПАСНО" : $"ВЕРФЬ · {Mathf.Sqrt(nearest):0} км";
            if (lastPortText != portTxt)
            {
                lastPortText = portTxt;
                portLabel.text = portTxt;
            }
            int target = gunning ? state.WeaponTarget : state.PilotTarget;
            bool selected = target != 0;
            if (!selected && contacts.Count == 0)
            {
                SetTargetStatus("Контактов нет");
                return;
            }
            var mob = state.Contacts.Mobs[(selected ? target : contacts.RowAt(0)) - 1];
            float distance = Vector2.Distance(shipPosition, mob.Position);
            int armor = mob.Armor;
            int shield = mob.Shield;
            if (gunning)
            {
                string status = !selected ? "Tab или клик — захват цели"
                    : distance > gunRange ? $"Вне дальности  |  Щит {shield}  Броня {armor}"
                    : $"Дрон {distance:0} км  |  Щит {shield}  Броня {armor}";
                SetTargetStatus(status);
                return;
            }
            if (!selected)
                SetTargetStatus($"Дрон {distance:0} км  |  Tab / клик — цель");
            else if (state.OrbitActive)
                SetTargetStatus($"Орбита {distance:0} / {state.OrbitDistance:0} км  |  O Стоп  |  1-3");
            else
                SetTargetStatus($"Цель {distance:0} км  |  1/2/3 Орбита");
        }

        private void SetTargetStatus(string text)
        {
            if (lastTargetText == text) return;
            lastTargetText = text;
            targetStatus.text = text;
        }

        public bool TryGetWorldPoint(Vector2 screenPoint, out Vector2 worldPoint)
        {
            worldPoint = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(map, screenPoint, null, out Vector2 point)
                || !map.rect.Contains(point))
                return false;

            worldPoint = center + 2f * viewRadius * (point / map.rect.size);
            for (int i = 0; i < stations.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(ports[i], screenPoint))
                {
                    worldPoint = Vector2.MoveTowards(stations[i].position, center, stations[i].dock * .8f);
                    break;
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
