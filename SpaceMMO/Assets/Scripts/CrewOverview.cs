using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    public sealed class CrewOverview : MonoBehaviour
    {
        public ContactPreview Preview;
        [SerializeField] private Image[] rows;
        [SerializeField] private Image[] cards;
        [SerializeField] private TMP_Text[] distances;
        [SerializeField] private Image[] health;
        [SerializeField] private Image[] shields;
        [SerializeField] private Image fire;
        [SerializeField] private TMP_Text fireLabel;
        [SerializeField] private Image[] slots;
        [SerializeField] private Image[] cooldowns;
        [SerializeField] private TMP_Text[] labels;
        [SerializeField] private TMP_Text[] assignments;
        private string[] contactNames;
        private DefenseConfig[] stats;
        private int[] masks;
        private bool[] pinned;
        private uint[] previousIds;
        private int scroll;
        private Vector2 origin;

        internal void Configure(DefenseConfig[] groups, DefenseConfig first, string title, TMP_FontAsset font)
        {
            int count = groups.Length * 2;
            origin = rows[0].rectTransform.anchoredPosition;
            contactNames = new string[count];
            stats = new DefenseConfig[count];
            masks = new int[count];
            pinned = new bool[count];
            previousIds = new uint[count];
            System.Array.Resize(ref rows, count);
            System.Array.Resize(ref cards, count);
            System.Array.Resize(ref distances, count);
            System.Array.Resize(ref health, count);
            System.Array.Resize(ref shields, count);
            System.Array.Resize(ref assignments, count);
            for (int i = 0; i < count; i++)
            {
                if (i >= 2)
                {
                    rows[i] = Instantiate(rows[1], rows[1].transform.parent, false);
                    cards[i] = Instantiate(cards[1], cards[1].transform.parent, false);
                    distances[i] = rows[i].transform.Find("Distance").GetComponent<TMP_Text>();
                    assignments[i] = cards[i].transform.Find("Assigned rails").GetComponent<TMP_Text>();
                    foreach (var image in cards[i].GetComponentsInChildren<Image>(true))
                    {
                        if (image.name == "Armor") health[i] = image;
                        if (image.name == "Shield") shields[i] = image;
                    }
                }
                stats[i] = i == 0 && first != null ? first : groups[i / 2];
                masks[i] = -1;
                string type = i < 6 ? "Drone" : i < 12 ? "Escort" : "Heavy";
                string name = contactNames[i] = i == 0 && first != null ? title : type + " D-" + (i + 1);
                cards[i].rectTransform.localScale = Vector3.one * .82f;
                SetName(rows[i], name, font);
                SetName(cards[i], name, font);
            }
        }

        private static void SetName(Image panel, string title, TMP_FontAsset font)
        {
            foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!label.name.Contains("D-")) continue;
                if (font != null) label.font = font;
                label.enableAutoSizing = true;
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = 8;
                label.text = title;
            }
        }

        internal void Scroll(Vector2 cursor, float wheel)
        {
            foreach (var row in rows)
                if (Contains(row, cursor))
                {
                    scroll += wheel < 0 ? 1 : -1;
                    return;
                }
        }

        internal string ContactName(int target) => target == 0 ? string.Empty : contactNames[target - 1];

        private string[] numbers;

        internal void ConfigureWeapons(int count)
        {
            int original = slots.Length;
            for (int i = count; i < original; i++) slots[i].gameObject.SetActive(false);
            System.Array.Resize(ref slots, count);
            System.Array.Resize(ref cooldowns, count);
            System.Array.Resize(ref labels, count);
            numbers = new string[count];
            for (int i = 0; i < count; i++)
            {
                if (i >= original)
                {
                    slots[i] = Instantiate(slots[0], slots[0].transform.parent, false);
                    labels[i] = slots[i].GetComponentInChildren<TMP_Text>(true);
                    cooldowns[i] = slots[i].transform.Find("Reload").GetComponent<Image>();
                }
                numbers[i] = (i + 1) + " ";
                int columns = Mathf.Min(6, count - i / 6 * 6);
                slots[i].rectTransform.anchoredPosition = new Vector2((i % 6 - (columns - 1) * .5f) * 118, 147 + i / 6 * 40);
            }
        }

        internal void ClearTargets() => System.Array.Clear(pinned, 0, pinned.Length);

        internal int PickRail(Vector2 cursor)
        {
            for (int i = 0; i < slots.Length; i++)
                if (Contains(slots[i], cursor))
                    return i;
            return -1;
        }

        private readonly Color idle = new Color(.045f, .105f, .15f, .96f);
        private readonly Color selected = new Color(.06f, .32f, .37f, .98f);

        internal int Pick(Vector2 cursor)
        {
            for (int i = 0; i < rows.Length; i++)
                if (Contains(rows[i], cursor) || Contains(cards[i], cursor))
                    return (i + 1);
            return 0;
        }

        private static bool Contains(Image image, Vector2 cursor) =>
            image.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, cursor);

        internal bool OnFireButton(Vector2 cursor) => Contains(fire, cursor);

        internal void Render(FlightSnapshot state, int target, bool seated, bool sight, bool gunner, SectorContactsView contacts, RailgunConfig[] configs)
        {
            bool visible = seated && !sight;
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
            if (!seated)
                System.Array.Clear(pinned, 0, pinned.Length);
            if (!visible)
                return;

            float height = ((RectTransform)transform).rect.height;
            int capacity = Mathf.Max(1, Mathf.FloorToInt((height + origin.y - 12) / 26));
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, contacts.Count - capacity));
            int cardCount = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                uint id = contacts.At((i + 1));
                if (previousIds[i] != id)
                {
                    pinned[i] = false;
                    previousIds[i] = id;
                }
                bool active = target == i + 1 && id != 0;
                int mask = 0;
                for (int j = 0; j < slots.Length; j++)
                    if (id != 0 && state.Rails[j].Target == id)
                        mask |= 1 << j;
                if (masks[i] != mask)
                {
                    masks[i] = mask;
                    string list = string.Empty;
                    for (int j = 0; j < slots.Length; j++)
                        if ((mask & (1 << j)) != 0)
                            list += numbers[j];
                    assignments[i].text = list;
                }
                pinned[i] |= active || mask != 0;
                bool showCard = id != 0 && pinned[i];
                cards[i].gameObject.SetActive(showCard);
                if (showCard) cardCount++;
                rows[i].color = cards[i].color = active ? selected : idle;
                if (id == 0)
                {
                    rows[i].gameObject.SetActive(false);
                    continue;
                }
                ref var mob = ref state.Contacts.Mobs[i];
                distances[i].SetText("{0:0} км", Vector2.Distance(state.Position, mob.Position));
                health[i].fillAmount = (float)mob.Armor / stats[i].armor;
                shields[i].fillAmount = (float)mob.Shield / Mathf.Max(1, stats[i].shield);
            }

            for (int j = 0; j < contacts.Count; j++)
            {
                int i = contacts.RowAt(j) - 1;
                bool show = j >= scroll && j < scroll + capacity;
                rows[i].gameObject.SetActive(show);
                if (show) rows[i].rectTransform.anchoredPosition = origin + Vector2.down * (26 * (j - scroll));
            }
            int columns = Mathf.Max(1, Mathf.FloorToInt((((RectTransform)transform).rect.width - 520) / 116));
            int card = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                if (!cards[i].gameObject.activeSelf) continue;
                int width = Mathf.Min(columns, cardCount - card / columns * columns);
                cards[i].rectTransform.anchoredPosition = new Vector2((card % columns - (width - 1) * .5f) * 116, -35 - card / columns * 48);
                card++;
            }

            bool available = !state.Protected && (gunner || state.Gunner == FlightAuthority.NoPilot);
            for (int i = 0; i < slots.Length; i++)
            {
                var rail = state.Rails[i];
                var config = configs[i];
                if (config == null)
                {
                    slots[i].color = Color.gray;
                    cooldowns[i].fillAmount = 0f;
                    labels[i].SetText("RG {0}   EMPTY", i + 1);
                    continue;
                }
                int row = state.Contacts.Row(rail.Target);
                Vector2 point = row == 0 ? state.Position : state.Contacts.Mobs[row - 1].Position;
                bool far = (point - state.Position).sqrMagnitude > config.range * config.range;
                slots[i].color = !available ? Color.gray : rail.Armed ? selected : idle;
                cooldowns[i].fillAmount = rail.Sequence == 0 ? 0f :
                    1f - Mathf.Clamp01(rail.Age / Mathf.Max(config.reload, config.travel));
                string format = !rail.Armed ? "RG {0}   OFF" : rail.Target == 0 ? "RG {0}   WAIT"
                    : far ? "RG {0}   D-{1} FAR" : "RG {0}   D-{1}";
                labels[i].SetText(format, i + 1, row);
                labels[i].color = rail.Retarget ? Color.yellow : Color.white;
            }
            fire.color = available && state.AutoFire ? selected : idle;
            fireLabel.SetText(state.Protected ? "SAFE ZONE   |   Weapons offline" : !available ? "Crew controls weapons" :
                state.AutoFire ? "Space  Stop all   |   G  Sight" : "Space  Arm all   |   G  Sight");
        }
    }
}
