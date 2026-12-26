using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class SectorMap
    {
        private readonly TMP_FontAsset font;
        private readonly Vector2 sector;
        private readonly SectorDefinition layout;
        private readonly float scale;
        private readonly RectTransform root, viewport, grid, ship;
        private readonly Canvas rootCanvas;
        private readonly RectTransform[] enemies;
        private readonly RectTransform[] lines = new RectTransform[ShipSimulation.MaxWaypoints];
        private readonly TMP_Text[] numbers = new TMP_Text[ShipSimulation.MaxWaypoints];
        private readonly TMP_Text status, hint, zoomText;
        private float zoom = 1f;
        private Vector2 pan;
        private const float MinZoom = 0.75f;
        private const float MaxZoom = 4.5f;
        private static readonly Color Aqua = new Color32(69, 237, 230, 255);
        private static readonly Color Amber = new Color32(255, 190, 83, 255);
        private static readonly Color Enemy = new Color32(255, 102, 65, 255);
        private static readonly Color Slate = new Color32(23, 55, 74, 255);
        public bool Open => root != null && root.gameObject.activeSelf;

        public SectorMap(TMP_FontAsset font, SectorDefinition definition, Vector2[] patrols, int legacyGroups)
        {
            this.font = font;
            layout = definition;
            var size = sector = definition.size;
            scale = Mathf.Min(1050 / size.x, 675 / size.y);
            var canvasGo = new GameObject("Sector map", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
            root = (RectTransform)canvasGo.transform;
            Hide();
            rootCanvas = canvasGo.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 510;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.GetComponent<Image>().color = new Color(.008f, .026f, .055f, 1f);

            Label(root, new Vector2(-345, 395), 360, 24, "СЕКТОР    /    " + definition.title, Color.white);
            status = Label(root, new Vector2(150, 395), 520, 18, "", Aqua);
            zoomText = Label(root, new Vector2(465, 395), 120, 18, "1.00x", Amber);

            Vector2 gridSize = sector * scale;
            viewport = new GameObject("Map Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(root, false);
            viewport.anchoredPosition = Vector2.zero;
            viewport.sizeDelta = new Vector2(Mathf.Max(1050f, gridSize.x), Mathf.Max(675f, gridSize.y));
            viewport.GetComponent<Image>().color = new Color32(5, 16, 28, 255);

            grid = Box(viewport, Vector2.zero, gridSize, new Color32(9, 26, 42, 255));
            for (int i = 0; i <= 14; i++)
                Box(grid, new Vector2((i / 14f - .5f) * grid.sizeDelta.x, 0), new Vector2(2, grid.sizeDelta.y), Slate);
            for (int i = 0; i <= 9; i++)
                Box(grid, new Vector2(0, (i / 9f - .5f) * grid.sizeDelta.y), new Vector2(grid.sizeDelta.x, 2), Slate);
            foreach (var p in layout.points)
            {
                if (p.kind == SectorKind.Entry) continue;
                if (p.definition && !p.definition.showOnMap) continue;
                if (!p.IsDock && p.kind == SectorKind.Object)
                    Box(grid, p.position * scale, Vector2.one * 9, Aqua);
                for (int i = 0; p.IsSafe && i < 48; i++)
                {
                    float angle = i * Mathf.PI / 24;
                    Vector2 dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    Box(grid, (p.position + dir * p.radius) * scale, Vector2.one * 3, Aqua);
                }
                if (p.IsDock) Box(grid, p.position * scale, Vector2.one * 16, Amber);
                Label(grid, p.position * scale + Vector2.up * 24, 150, 16, p.Title,
                    p.IsDock ? Amber : Aqua);
            }
            for (int i = 0; i < legacyGroups; i++)
            {
                string type = i < 3 ? "Дроны" : i < 6 ? "Эскорт" : "Тяжёлые";
                Vector2 point = patrols[i] * scale;
                Label(grid, point + Vector2.up * 19, 110, 16, type, i < 3 ? Amber : Enemy);
            }
            enemies = new RectTransform[patrols.Length * 2];
            for (int i = 0; i < enemies.Length; i++)
            {
                enemies[i] = Box(grid, Vector2.zero, Vector2.one * 8, Enemy);
                enemies[i].localRotation = Quaternion.Euler(0, 0, 45);
            }
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Box(grid, Vector2.zero, Vector2.one, Aqua);
                var badge = Box(grid, Vector2.zero, Vector2.one * 28, Slate);
                numbers[i] = Label(badge, Vector2.zero, 30, 19, (i + 1).ToString(), Color.white);
            }
            ship = Box(grid, Vector2.zero, new Vector2(10, 16), Aqua);
            Box(ship, new Vector2(0, 10), new Vector2(4, 6), Color.white);
            hint = Label(root, new Vector2(0, -378), 1120, 18, "", Color.white);
            Label(root, new Vector2(0, -417), 1180, 16,
                $"<color=#45EDE6>Корабль</color>      <color=#FF6641>Противники</color>      {size.x * SpaceUnits.Kilometres:0.##} × {size.y * SpaceUnits.Kilometres:0.##} км      Колесо: масштаб      ПКМ/СКМ: сдвиг      R: сброс      M/Esc: закрыть", Color.white);
        }

        public void Show() => root.gameObject.SetActive(true);
        public void Hide() => root.gameObject.SetActive(false);
        public void Dispose() { if (root != null) Object.Destroy(root.gameObject); }

        public void ResetView()
        {
            zoom = 1f;
            pan = Vector2.zero;
            ApplyTransform();
        }

        public void Zoom(Vector2 cursor, float wheel)
        {
            if (wheel == 0f || !Open) return;
            float step = Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
            float nextZoom = Mathf.Clamp(zoom * Mathf.Pow(1.18f, step), MinZoom, MaxZoom);
            if (Mathf.Approximately(nextZoom, zoom)) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, cursor, null, out Vector2 cursorVp) &&
                viewport.rect.Contains(cursorVp))
            {
                Vector2 gridPoint = (cursorVp - pan) / zoom;
                zoom = nextZoom;
                pan = cursorVp - gridPoint * zoom;
            }
            else
            {
                zoom = nextZoom;
            }
            ApplyTransform();
        }

        public void Pan(Vector2 screenDelta)
        {
            if (!Open || screenDelta == Vector2.zero) return;
            float canvasScale = rootCanvas != null && rootCanvas.scaleFactor > 0.1f ? rootCanvas.scaleFactor : 1f;
            pan += screenDelta / canvasScale;
            ApplyTransform();
        }

        private void ApplyTransform()
        {
            float maxX = Mathf.Max(0f, (grid.sizeDelta.x * zoom - viewport.sizeDelta.x) * 0.5f);
            float maxY = Mathf.Max(0f, (grid.sizeDelta.y * zoom - viewport.sizeDelta.y) * 0.5f);
            pan.x = Mathf.Clamp(pan.x, -maxX, maxX);
            pan.y = Mathf.Clamp(pan.y, -maxY, maxY);
            grid.localScale = Vector3.one * zoom;
            grid.anchoredPosition = pan;
            if (zoomText != null) zoomText.SetText("{0:0.00}x", zoom);
        }

        public bool TryDestination(Vector2 cursor, out Vector2 point)
        {
            point = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, cursor, null, out var vpLocal) ||
                !viewport.rect.Contains(vpLocal)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, cursor, null, out var local) ||
                !grid.rect.Contains(local)) return false;
            point = local / scale;
            foreach (var p in layout.points)
                if (p.IsDock && (local - p.position * scale).sqrMagnitude <= 144)
                {
                    point = Vector2.MoveTowards(p.position, ship.anchoredPosition / scale, p.dock * .8f);
                    break;
                }
            return true;
        }

        public void Draw(FlightSnapshot state, bool helm)
        {
            ship.anchoredPosition = state.Position * scale;
            ship.localRotation = Quaternion.Euler(0, 0, -state.Heading);
            for (int i = 0; i < enemies.Length; i++)
            {
                var mob = state.Contacts.Mobs[i];
                enemies[i].gameObject.SetActive(mob.Id != 0);
                enemies[i].anchoredPosition = mob.Position * scale;
            }
            Vector2 previous = ship.anchoredPosition;
            float total = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                bool active = i < state.WaypointCount;
                var badge = (RectTransform)numbers[i].transform.parent;
                if (lines[i].gameObject.activeSelf != active)
                {
                    lines[i].gameObject.SetActive(active);
                    badge.gameObject.SetActive(active);
                }
                if (!active) continue;
                Vector2 next = state.Waypoints[i] * scale;
                Vector2 delta = next - previous;
                total += delta.magnitude;
                lines[i].anchoredPosition = (next + previous) * .5f;
                lines[i].sizeDelta = new Vector2(delta.magnitude, 3);
                lines[i].localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                badge.anchoredPosition = next;
                previous = next;
            }
            float metres = Mathf.Round(total / scale * SpaceUnits.Metres);
            if (!state.HasDestination && !state.RouteActive) status.SetText("Маршрут не задан");
            else status.SetText(state.RouteActive
                ? (metres < 1000 ? "Маршрут   {0} / {1}     Осталось   {2} м" : "Маршрут   {0} / {1}     Осталось   {2:1} км")
                : (metres < 1000 ? "Пауза   {0} / {1}     Осталось   {2} м" : "Пауза   {0} / {1}     Осталось   {2:1} км"),
                state.WaypointCount, lines.Length, metres < 1000 ? metres : metres / 1000f);
            hint.text = state.Docked ? "Для прокладки маршрута отстыкуйтесь" :
                !helm ? "Прокладывать маршрут можно за штурвалом или во вкладке навигации капитана" :
                state.WaypointCount == lines.Length ? "Достигнут лимит точек. ЛКМ начнёт новый маршрут" :
                "ЛКМ   Новый маршрут          Shift + ЛКМ   Добавить точку";
        }

        private TMP_Text Label(Transform parent, Vector2 pos, float width, int size, string value, Color color)
        {
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.anchoredPosition = pos;
            text.rectTransform.sizeDelta = new Vector2(width, size + 8);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.text = value;
            return text;
        }

        private static RectTransform Box(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var image = new GameObject("Map element", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            image.color = color;
            return rect;
        }
    }
}
