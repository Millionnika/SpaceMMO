using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    public sealed partial class CrewOverview
    {
        private enum Filter { All, PvE, PvP, Structures }
        private Filter filter;
        private static readonly Color MobIconColor = new(.97f, .29f, .33f);
        private static readonly Color PlayerIconColor = new(.68f, .72f, .76f);
        private static Sprite[] shipIcons;
        private Sprite[] hullIcons;
        private readonly Image[] playerIcons = new Image[7];
        private readonly Image[] tabs = new Image[4];
        private readonly List<Contact> list = new();
        private readonly Image[] extra = new Image[7];
        private readonly TMP_Text[] titles = new TMP_Text[7], ranges = new TMP_Text[7];
        private readonly int[] lastRangeMetres = new int[7];
        private readonly Contact[] visibleRows = new Contact[7];
        private readonly Dictionary<SectorPoint, Transform> models = new();
        private PrototypeNetwork source;
        private FleetView pilotNames;
        private SectorDefinition layout;
        private Image approach, orbit;
        internal Vector2 PeerPosition => peer.Position;
        internal SectorPoint Inspected => inspected;
        internal Transform StructureModel => inspected != null && models.TryGetValue(inspected, out var model) ? model : null;
        internal void BindOverview(PrototypeNetwork network, SectorDefinition sector, FleetView fleet, HullDefinition[] hulls)
        {
            source = network;
            pilotNames = fleet;
            layout = sector;
            hullIcons = System.Array.ConvertAll(hulls, hull => ShipIcon(hull.shipClass));
        }
        internal void RegisterModel(SectorPoint point, Transform model) => models[point] = model;
        internal void ClearInspection() => inspected = null;

        private struct Contact
        {
            public float Distance;
            public int Mob;
            public uint Player;
            public SectorPoint Structure;
            public string Name;
            public Sprite Icon;
        }

        private void Inspect(SectorPoint point)
        {
            inspected = point;
            objectPortrait.Set(point.Title, point.definition?.icon);
        }

        private void BuildFilters(TMP_FontAsset font)
        {
            if (overviewPanel.TryGetComponent<HudPanel>(out var panel)) panel.showHeader = false;
            var header = overviewPanel.Find("Header");
            if (header) header.gameObject.SetActive(false);
            string[] names = { "Все", "PvE", "PvP", "Постройки" };
            for (int i = 0; i < tabs.Length; i++)
            {
                float width = i == 3 ? 84 : 46;
                tabs[i] = EveUi.Box(overviewPanel, names[i], new Vector2(i == 3 ? 72 : -91 + i * 48, 110),
                    new Vector2(width, 22), idle);
                EveUi.Text(tabs[i].transform, font, names[i], Vector2.zero, new Vector2(width, 20), 11, Color.white);
            }
            System.Array.Fill(lastRangeMetres, -1);
            var host = overviewPanel.Find("Rows Clip");
            for (int i = 0; i < extra.Length; i++)
            {
                extra[i] = EveUi.Box(host, "Contact", origin + Vector2.down * (24 * i), new Vector2(216, 22), idle);
                playerIcons[i] = EveUi.Box(extra[i].transform, "Ship class", new Vector2(-94, 0),
                    new Vector2(12, 12), PlayerIconColor);
                playerIcons[i].raycastTarget = false;
                titles[i] = EveUi.Text(extra[i].transform, font, "", new Vector2(-24,0), new Vector2(126,20),
                    11, Color.white, TextAlignmentOptions.Left);
                titles[i].textWrappingMode = TextWrappingModes.NoWrap;
                titles[i].overflowMode = TextOverflowModes.Ellipsis;
                titles[i].richText = false;
                ranges[i] = EveUi.Text(extra[i].transform, font, "", new Vector2(72,0), new Vector2(62,20), 11, Color.white);
            }
            approach = ManeuverIcon(false);
            orbit = ManeuverIcon(true);
        }

        private static Sprite ShipIcon(string shipClass)
        {
            shipIcons ??= CreateShipIcons();
            return shipIcons[ShipClassCatalog.Index(shipClass)];
        }

        private static Sprite[] CreateShipIcons()
        {
            // Clockwise outlines on a 16 × 16 grid, starting at the nose.
            Vector2[][] outlines =
            {
                Shape(6,12, 10,12, 12,10, 12,6, 10,4, 6,4, 4,6, 4,10),
                Shape(8,14, 11,11, 12,7, 8,3, 4,7, 5,11),
                Shape(8,15, 14,4, 8,6, 2,4),
                Shape(8,14, 14,9, 12,4, 4,4, 2,9),
                Shape(8,15, 12,10, 14,9, 12,3, 4,3, 2,9, 4,10),
                Shape(8,15, 11,11, 11,7, 14,4, 11,2, 5,2, 2,4, 5,7, 5,11),
                Shape(8,15, 14,11, 15,7, 11,2, 5,2, 1,7, 2,11),
                Shape(8,15, 11,13, 14,13, 14,5, 11,2, 5,2, 2,5, 2,13, 5,13),
                Shape(5,14, 11,14, 15,10, 15,4, 11,4, 8,2, 5,4, 1,4, 1,10),
                Shape(8,16, 15,12, 13,8, 15,5, 10,1, 6,1, 1,5, 3,8, 1,12),
                Shape(8,14, 14,8, 8,2, 2,8)
            };
            const int tile = 32;
            var atlas = new Texture2D(tile * outlines.Length, tile, TextureFormat.RGBA32, false)
            {
                name = "Overview ship classes", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[atlas.width * tile];
            for (int i = 0; i < outlines.Length; i++)
                for (int y = 0; y < tile; y++)
                    for (int x = 0; x < tile; x++)
                    {
                        bool inside = ContainsPoint(outlines[i], (x + .5f) / 2f, (y + .5f) / 2f);
                        pixels[y * atlas.width + i * tile + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                    }
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            var sprites = new Sprite[outlines.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i] = Sprite.Create(atlas, new Rect(i * tile, 0, tile, tile),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                sprites[i].name = ShipClassCatalog.Names[i];
                sprites[i].hideFlags = HideFlags.HideAndDontSave;
            }
            return sprites;
        }

        private static Vector2[] Shape(params int[] coordinates)
        {
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2(coordinates[2 * i], coordinates[2 * i + 1]);
            return points;
        }

        private static bool ContainsPoint(Vector2[] outline, float x, float y)
        {
            bool inside = false;
            for (int i = 0, previous = outline.Length - 1; i < outline.Length; previous = i++)
            {
                var a = outline[previous];
                var b = outline[i];
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private Image ManeuverIcon(bool circle)
        {
            var button = EveUi.Box(Preview.panel, circle ? "Орбита" : "Сближение", Vector2.zero, new Vector2(36,24), EveUi.HeaderBg);
            var rect = button.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchoredPosition = new Vector2(circle ? 59 : 21, 14);
            void Line(float x, float y, float length, float angle)
            {
                var stroke = EveUi.Box(rect, "Stroke", new Vector2(x,y), new Vector2(length,1.7f), Color.white);
                stroke.rectTransform.localRotation = Quaternion.Euler(0,0,angle);
            }
            float cx = circle ? 0 : 9;
            Line(cx,0,5,0);
            Line(cx,1.5f,4,0);
            Line(cx,-1.5f,4,0);
            if (circle)
            {
                for (int i = 0; i < 17; i++)
                {
                    float angle = i * 15 * Mathf.Deg2Rad;
                    Line(8 * Mathf.Cos(angle), 8 * Mathf.Sin(angle), 2.5f, i * 15 + 90);
                }
                Line(6,0,6,-55);
                Line(10,0,6,55);
            }
            else
            {
                Line(-5,0,14,0);
                Line(-1,2.5f,7,-45);
                Line(-1,-2.5f,7,45);
            }
            return button;
        }

        internal bool ManeuverAt(Vector2 cursor, out bool circle)
        {
            circle = Contains(orbit, cursor);
            return circle || Contains(approach, cursor);
        }

        private void DrawList(FlightSnapshot state, SectorContactsView contacts)
        {
            list.Clear();
            for (int i = 0; i < tabs.Length; i++) tabs[i].color = (int)filter == i ? selected : EveUi.HeaderBg;
            if (filter is Filter.All or Filter.PvE)
                for (int j = 0; j < contacts.Count; j++)
                {
                    int i = contacts.RowAt(j) - 1;
                    float distance = Vector2.Distance(state.Position, state.Contacts.Mobs[i].Position);
                    if (distance <= state.SensorRange) list.Add(new Contact { Distance = distance, Mob = i + 1 });
                }
            if (source && filter != Filter.Structures)
                for (int i = 0; i < source.PeerCount; i++)
                {
                    var pilot = source.Peers[i];
                    float distance = Vector2.Distance(state.Position, pilot.Position);
                    if (distance <= state.SensorRange) list.Add(new Contact { Distance = distance, Player = pilot.Id, Name = pilotNames.NameAt(i),
                        Icon = pilot.Hull < hullIcons.Length ? hullIcons[pilot.Hull] : ShipIcon(null) });
                }
            if (layout && filter is Filter.All or Filter.Structures)
                foreach (var item in layout.points)
                    if (item.IsStructure) list.Add(new Contact { Distance = Vector2.Distance(state.Position, item.position), Structure = item });
            list.Sort(compareDistance);
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, list.Count - extra.Length));
            for (int i = 0; i < extra.Length; i++)
            {
                var old = visibleRows[i];
                var entry = visibleRows[i] = scroll + i < list.Count ? list[scroll + i] : default;
                if (old.Mob != 0 && old.Mob != entry.Mob) rows[old.Mob - 1].gameObject.SetActive(false);
            }
            for (int i = 0; i < extra.Length; i++)
            {
                var entry = visibleRows[i];
                bool structure = entry.Structure != null;
                bool showExtra = structure || entry.Player != 0;
                if (extra[i].gameObject.activeSelf != showExtra)
                    extra[i].gameObject.SetActive(showExtra);
                if (entry.Mob != 0)
                {
                    var row = rows[entry.Mob - 1];
                    if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
                    var position = origin + Vector2.down * (24 * i);
                    if (row.rectTransform.anchoredPosition != position) row.rectTransform.anchoredPosition = position;
                }
                else if (showExtra)
                {
                    extra[i].color = (structure ? inspected == entry.Structure : peer.Id == entry.Player) ? selected : idle;
                    playerIcons[i].enabled = !structure;
                    playerIcons[i].sprite = entry.Icon;
                    titles[i].text = structure ? entry.Structure.Title : entry.Name;
                    titles[i].color = structure ? new Color(1,.79f,.38f) : EveUi.Accent;
                    int metres = Mathf.RoundToInt(entry.Distance * SpaceUnits.Metres);
                    if (lastRangeMetres[i] != metres)
                    {
                        lastRangeMetres[i] = metres;
                        SpaceUnits.SetDistance(ranges[i], entry.Distance);
                    }
                }
            }
        }

        private static readonly System.Comparison<Contact> compareDistance = (a, b) => a.Distance.CompareTo(b.Distance);

        internal bool PickExtra(Vector2 cursor, FleetView fleet)
        {
            for (int i = 0; i < tabs.Length; i++)
                if (Contains(tabs[i], cursor))
                {
                    filter = (Filter)i;
                    scroll = 0;
                    return true;
                }
            for (int i = 0; i < extra.Length; i++)
                if (Contains(extra[i], cursor))
                {
                    var entry = visibleRows[i];
                    fleet.SelectedId = entry.Player;
                    if (entry.Structure != null) Inspect(entry.Structure);
                    else ClearInspection();
                    return true;
                }
            return false;
        }
    }
}
