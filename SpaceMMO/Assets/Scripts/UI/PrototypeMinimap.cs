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
        private RectTransform altitudeMarker;
        private TMP_Text shieldBarText, armorBarText, capText, footerStatsText;
        private Image shieldTrail, armorTrail, capRing;
        private float shieldCur = 1f, shieldTrailPct = 1f, shieldHold;
        private float armorCur = 1f, armorTrailPct = 1f, armorHold;
        private bool barsInit;
        private int lastScrap = -1, lastXp = -1;

        internal bool ContainsMap(Vector2 cursor) =>
            map != null && map.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(map, cursor);

        internal void ConfigureCompactEveHud(TMP_FontAsset font)
        {
            if (defenseBox != null) return;
            defenseBox = (RectTransform)shipShield.transform.parent;
            defenseBox.anchorMin = defenseBox.anchorMax = new Vector2(.5f, 0f);
            defenseBox.pivot = new Vector2(.5f, .5f);
            defenseBox.anchoredPosition = new Vector2(-146f, 70f);
            defenseBox.sizeDelta = new Vector2(268f, 92f);
            var bg = defenseBox.GetComponent<Image>();
            if (bg) bg.color = EveUi.PanelBg;
            EveUi.AddBorder(defenseBox, EveUi.BorderIdle, 1.5f);

            var existingHdr = defenseBox.Find("Header");
            if (existingHdr == null)
            {
                var hdr = EveUi.Box(defenseBox, "Header", new Vector2(0f, 37f), new Vector2(268f, 18f), EveUi.HeaderBg);
                EveUi.Text(hdr.transform, font, "СОСТОЯНИЕ КОРАБЛЯ", new Vector2(-48f, 0f), new Vector2(156f, 16f), 10.5f, Color.white, TextAlignmentOptions.Left);
            }

            defenseBox.Find("Telemetry")?.gameObject.SetActive(false);
            var gauge = defenseBox.Find("Altitude Gauge") as RectTransform;
            if (!gauge)
            {
                gauge = EveUi.Rect(defenseBox, "Altitude Gauge", new Vector2(119f, -8f), new Vector2(16f, 60f));
                EveUi.Box(gauge, "Track", Vector2.zero, new Vector2(2f, 54f), EveUi.BorderIdle);
                for (int i = -1; i <= 1; i++)
                    EveUi.Box(gauge, "Tick", new Vector2(0f, 27f * i), new Vector2(9f, 1.5f), EveUi.Muted);
                EveUi.Box(gauge, "Marker", Vector2.zero, new Vector2(15f, 3f), EveUi.Accent);
            }
            altitudeMarker = (RectTransform)gauge.Find("Marker");


            // Скрываем старый плоский текст — теперь значения встроены в сами полосы (как в Rogulike AI 1 / EVE).
            if (defenseText != null) defenseText.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            if (defenseText != null) defenseText.gameObject.SetActive(false);

            void SetupBar(string trackName, Image fill, float y, Color fillColor, out Image trail, out TMP_Text valueLbl, string title)
            {
                var trackImg = defenseBox.Find(trackName)?.GetComponent<Image>();
                if (trackImg == null)
                    trackImg = EveUi.Box(defenseBox, trackName, new Vector2(-28f, y), new Vector2(190f, 17f), new Color(.04f, .08f, .13f, .98f));
                trackImg.sprite = null;
                var trt = trackImg.rectTransform;
                trt.anchoredPosition = new Vector2(-28f, y);
                trt.sizeDelta = new Vector2(190f, 17f);
                trackImg.color = new Color(.04f, .08f, .13f, .98f);
                EveUi.AddBorder(trt, new Color(.16f, .40f, .55f, .95f), 1f);

                trail = EveUi.Box(trt, trackName + " Trail", Vector2.zero, new Vector2(188f, 15f), new Color(1f, 1f, 1f, .42f));
                trail.sprite = EveUi.SolidSprite;
                trail.type = Image.Type.Filled;
                trail.fillMethod = Image.FillMethod.Horizontal;
                trail.fillOrigin = (int)Image.OriginHorizontal.Left;

                var frt = fill.rectTransform;
                frt.SetParent(trt, false);
                frt.anchorMin = frt.anchorMax = new Vector2(.5f, .5f);
                frt.anchoredPosition = Vector2.zero;
                frt.sizeDelta = new Vector2(188f, 15f);
                fill.sprite = EveUi.SolidSprite;
                fill.color = fillColor;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                frt.SetAsLastSibling();

                var lbl = EveUi.Text(trt, font, title, Vector2.zero, Vector2.zero, 9.5f, new Color(.92f, .97f, 1f), TextAlignmentOptions.Left);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(6f, 0f);
                lbl.rectTransform.offsetMax = new Vector2(-6f, 0f);
                lbl.rectTransform.SetAsLastSibling();

                valueLbl = EveUi.Text(trt, font, "0 / 0", Vector2.zero, Vector2.zero, 10f, Color.white, TextAlignmentOptions.Right);
                valueLbl.rectTransform.anchorMin = Vector2.zero;
                valueLbl.rectTransform.anchorMax = Vector2.one;
                valueLbl.rectTransform.offsetMin = new Vector2(6f, 0f);
                valueLbl.rectTransform.offsetMax = new Vector2(-6f, 0f);
                valueLbl.rectTransform.SetAsLastSibling();
            }

            SetupBar("Shield Track", shipShield, 11f, new Color(.18f, .68f, .98f, .96f), out shieldTrail, out shieldBarText, "ЩИТ");
            SetupBar("Armor Track", shipArmor, -11f, new Color(.94f, .58f, .18f, .96f), out armorTrail, out armorBarText, "БРОНЯ");

            footerStatsText = EveUi.Text(defenseBox, font, "ЛОМ 0   ·   ОПЫТ 0", new Vector2(-28f, -31f), new Vector2(190f, 15f), 9.5f, EveUi.Muted, TextAlignmentOptions.Left);

            // Правый круговой индикатор скорости / тяги в стиле EVE
            var capBg = EveUi.Box(defenseBox, "Cap Dial", new Vector2(90f, -8f), new Vector2(42f, 52f), new Color(.04f, .08f, .12f, .96f));
            var ringSprite = Resources.Load<Sprite>("TargetRing");
            if (ringSprite != null)
            {
                capBg.sprite = ringSprite;
                capBg.color = new Color(.12f, .24f, .34f, .95f);
                capRing = EveUi.Box(capBg.transform, "Cap Ring", Vector2.zero, new Vector2(40f, 50f), new Color(.95f, .78f, .32f, 1f));
                capRing.sprite = ringSprite;
                capRing.type = Image.Type.Filled;
                capRing.fillMethod = Image.FillMethod.Radial360;
                capRing.fillOrigin = (int)Image.Origin360.Bottom;
                capRing.fillAmount = 1f;
            }
            capText = EveUi.Text(capBg.transform, font, "0\nм/с", Vector2.zero, new Vector2(44f, 36f), 9.5f, Color.white);

            // Компактная миникарта в левом верхнем углу, как в EVE.
            map.sizeDelta = new Vector2(158f, 158f);
            var mapBg = map.GetComponent<Image>();
            if (mapBg) mapBg.color = EveUi.PanelBg;
            var statusPanel = (RectTransform)targetStatus.transform.parent;
            statusPanel.anchorMin = statusPanel.anchorMax = new Vector2(.5f, 0f);
            statusPanel.anchoredPosition = new Vector2(146f, 96f);
            statusPanel.sizeDelta = new Vector2(290f, 20f);
            var statusBg = statusPanel.GetComponent<Image>();
            if (statusBg) statusBg.color = EveUi.PanelBg;
            EveUi.AddBorder(statusPanel, EveUi.BorderIdle, 1.2f);
            if (targetStatus != null)
            {
                targetStatus.fontSize = 11f;
                targetStatus.transform.parent.gameObject.SetActive(false);
            }
        }

        private static void UpdateTrailBar(ref float cur, ref float trail, ref float hold, Image fill, Image trailImg, float target, float dt)
        {
            target = Mathf.Clamp01(target);
            if (target < cur - .002f) hold = .18f;
            cur = Mathf.Lerp(cur, target, 1f - Mathf.Exp(-16f * dt));
            if (target >= trail) { trail = Mathf.MoveTowards(trail, target, dt * 2.5f); hold = 0f; }
            else if (hold > 0f) hold = Mathf.Max(0f, hold - dt);
            else trail = Mathf.MoveTowards(trail, cur, dt * .85f);
            if (fill != null) fill.fillAmount = cur;
            if (trailImg != null) trailImg.fillAmount = Mathf.Max(cur, trail);
        }

        internal void ShowDefense(FlightSnapshot state, DefenseConfig config)
        {
            float dt = Time.unscaledDeltaTime;
            float shPct = state.MaxShipShield > 0 ? (float)state.ShipShield / state.MaxShipShield : 0f;
            float arPct = config.armor > 0 ? (float)state.ShipArmor / config.armor : 0f;
            if (!barsInit)
            {
                barsInit = true;
                shieldCur = shieldTrailPct = shPct;
                armorCur = armorTrailPct = arPct;
            }
            UpdateTrailBar(ref shieldCur, ref shieldTrailPct, ref shieldHold, shipShield, shieldTrail, shPct, dt);
            UpdateTrailBar(ref armorCur, ref armorTrailPct, ref armorHold, shipArmor, armorTrail, arPct, dt);

            if (state.Respawns != lastRespawns)
            {
                lastRespawns = state.Respawns;
                respawnNoticeUntil = Time.unscaledTime + 2f;
                lastShield = -1;
            }
            int sp = Mathf.RoundToInt(state.Speed * 10f);
            int alt = Mathf.RoundToInt(state.Altitude * 10f);
            if (sp != lastSpeedDec || alt != lastAltDec)
            {
                lastSpeedDec = sp;
                lastAltDec = alt;
                if (altitudeMarker)
                    altitudeMarker.anchoredPosition = Vector2.up * (27f * state.Altitude / ShipSimulation.AltitudeLimit);
                if (capText != null)
                    capText.text = $"{state.Speed * SpaceUnits.Metres:0.#}\nм/с";
                if (capRing != null)
                    capRing.fillAmount = Mathf.Clamp01(state.Speed / 9f);
            }
            if (footerStatsText != null && (lastScrap != state.CargoUsed || lastXp != state.Experience))
            {
                lastScrap = state.CargoUsed;
                lastXp = state.Experience;
                footerStatsText.text = $"ГРУЗ {lastScrap}   ·   КР {state.Credits}   ·   ОПЫТ {lastXp}";
            }
            if (lastShield == state.ShipShield && lastArmor == state.ShipArmor && lastMaxShield == state.MaxShipShield)
                return;
            lastShield = state.ShipShield;
            lastArmor = state.ShipArmor;
            lastMaxShield = state.MaxShipShield;
            if (shieldBarText != null) shieldBarText.SetText("{0} / {1}", lastShield, lastMaxShield);
            if (armorBarText != null) armorBarText.SetText("{0} / {1}", lastArmor, config.armor);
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
                defenseBox.anchoredPosition = new Vector2(-146f, 70f);
            var panel = (RectTransform)targetStatus.transform.parent;
            panel.SetParent(map.parent, false);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0f);
            panel.pivot = new Vector2(.5f, .5f);
            if (sight)
            {
                panel.anchoredPosition = new Vector2(146f, 70f);
                panel.sizeDelta = new Vector2(272f, 28f);
            }
            else
            {
                panel.anchoredPosition = new Vector2(150f, 96f);
                panel.sizeDelta = new Vector2(288f, 20f);
            }
            if (!helm && !sight && string.IsNullOrEmpty(targetStatus.text))
                panel.gameObject.SetActive(false);
        }

        public void SetMapVisible(bool visible)
        {
            map.gameObject.SetActive(visible);
            if (!visible && targetStatus != null)
            {
                lastTargetText = string.Empty;
                targetStatus.text = string.Empty;
                targetStatus.transform.parent.gameObject.SetActive(false);
            }
        }

        internal bool IsMapVisible => map != null && map.gameObject.activeInHierarchy;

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
            bool gunning, float gunRange, Vector2? focus = null, bool inspectingPilot = false)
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
            string portTxt = state.Docked ? "ВЕРФЬ · ДОК" : state.Protected ? "БЕЗОПАСНО" : $"ВЕРФЬ · {SpaceUnits.Distance(Mathf.Sqrt(nearest))}";
            if (lastPortText != portTxt)
            {
                lastPortText = portTxt;
                portLabel.text = portTxt;
            }
            int target = gunning ? state.WeaponTarget : state.PilotTarget;
            bool selected = target != 0;
            var statusPanel = targetStatus != null ? targetStatus.transform.parent.gameObject : null;
            if (focus.HasValue)
            {
                if (statusPanel && !statusPanel.activeSelf) statusPanel.SetActive(true);
                string kind = inspectingPilot ? "Игрок" : "Объект";
                SetTargetStatus($"{kind}  {SpaceUnits.Distance(Vector2.Distance(state.Position, focus.Value))}  |  Shift+A · Сближение");
                return;
            }
            if (!selected && contacts.Count == 0)
            {
                SetTargetStatus(string.Empty);
                if (statusPanel != null && statusPanel.activeSelf) statusPanel.SetActive(false);
                return;
            }
            if (statusPanel != null && !statusPanel.activeSelf) statusPanel.SetActive(true);
            var mob = state.Contacts.Mobs[(selected ? target : contacts.RowAt(0)) - 1];
            float distance = Vector2.Distance(shipPosition, mob.Position);
            int armor = mob.Armor;
            int shield = mob.Shield;
            if (gunning)
            {
                string status = !selected ? "Tab или клик — захват цели"
                    : distance > gunRange ? $"Вне дальности  |  Щит {shield}  Броня {armor}"
                    : $"Дрон {SpaceUnits.Distance(distance)}  |  Щит {shield}  Броня {armor}";
                SetTargetStatus(status);
                return;
            }
            if (!selected)
                SetTargetStatus($"Дрон {SpaceUnits.Distance(distance)}  |  Tab / клик — цель");
            else if (state.OrbitActive)
                SetTargetStatus($"Орбита {SpaceUnits.Distance(distance)} / {SpaceUnits.Distance(state.OrbitDistance)}  |  O Стоп  |  1-3");
            else
                SetTargetStatus($"Цель {SpaceUnits.Distance(distance)}  |  1/2/3 Орбита");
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
