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
        internal void BindOverview(PrototypeNetwork network, SectorDefinition sector, FleetView fleet)
        {
            source = network;
            pilotNames = fleet;
            layout = sector;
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
                titles[i] = EveUi.Text(extra[i].transform, font, "", new Vector2(-32,0), new Vector2(142,20),
                    11, Color.white, TextAlignmentOptions.Left);
                titles[i].textWrappingMode = TextWrappingModes.NoWrap;
                titles[i].overflowMode = TextOverflowModes.Ellipsis;
                titles[i].richText = false;
                ranges[i] = EveUi.Text(extra[i].transform, font, "", new Vector2(72,0), new Vector2(62,20), 11, Color.white);
            }
            approach = ManeuverIcon(false);
            orbit = ManeuverIcon(true);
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
                    if (distance <= state.SensorRange) list.Add(new Contact { Distance = distance, Player = pilot.Id, Name = pilotNames.NameAt(i) });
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
