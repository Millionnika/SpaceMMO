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
        private int patrol = -1;
        private readonly string[] contactNames = new string[2];
        private string startingName;
        private DefenseConfig startingDefense;

        internal void SetStartingContact(string title, TMP_FontAsset font, DefenseConfig defense)
        {
            startingName = title;
            startingDefense = defense;
            foreach (var panel in new[] { rows[0], cards[0] })
                foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
                    if (label.text.Contains("D-"))
                    {
                        if (font != null) label.font = font;
                        label.enableAutoSizing = true;
                        label.fontSizeMax = label.fontSize;
                        label.fontSizeMin = 8;
                    }
        }

        internal string ContactName(byte target) => target == 0 ? string.Empty : contactNames[target - 1];

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var rect = cards[i].rectTransform;
                rect.localScale = new Vector3(.82f, .82f, 1f);
                rect.anchoredPosition = new Vector2(i == 0 ? -60f : 60f, -35f);
            }
        }
        private readonly string[] numbers = { "1 ", "2 ", "3 ", "4 " };

        internal void ClearTargets() => pinned[0] = pinned[1] = false;

        internal int PickRail(Vector2 cursor)
        {
            for (int i = 0; i < slots.Length; i++)
                if (Contains(slots[i], cursor))
                    return i;
            return -1;
        }

        private readonly int[] masks = { -1, -1 };
        private readonly bool[] pinned = new bool[2];
        private readonly Color idle = new Color(.045f, .105f, .15f, .96f);
        private readonly Color selected = new Color(.06f, .32f, .37f, .98f);

        internal byte Pick(Vector2 cursor)
        {
            for (int i = 0; i < rows.Length; i++)
                if (Contains(rows[i], cursor) || Contains(cards[i], cursor))
                    return (byte)(i + 1);
            return 0;
        }

        private static bool Contains(Image image, Vector2 cursor) =>
            image.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, cursor);

        internal bool OnFireButton(Vector2 cursor) => Contains(fire, cursor);

        internal void Render(FlightSnapshot state, byte target, bool seated, bool sight, bool gunner, DefenseConfig defense, RailgunConfig[] configs)
        {
            bool visible = seated && !sight;
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
            if (!seated)
                pinned[0] = pinned[1] = false;
            if (!visible)
                return;

            if (patrol != state.Patrol)
            {
                patrol = state.Patrol;
                string type = patrol < 3 ? "Drone" : patrol < 6 ? "Escort" : "Heavy";
                for (int i = 0; i < 2; i++)
                {
                    string name = contactNames[i] = i == 0 && patrol == 0 && startingDefense != null
                        ? startingName : type + "  D-" + (i + 1);
                    foreach (var label in rows[i].GetComponentsInChildren<TMP_Text>(true))
                        if (label != distances[i] && label.name.Contains("D-")) label.text = name;
                    foreach (var label in cards[i].GetComponentsInChildren<TMP_Text>(true))
                        if (label != assignments[i] && label.name.Contains("D-")) label.text = name;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                bool active = target == i + 1;
                int mask = 0;
                for (int j = 0; j < slots.Length; j++)
                    if (state.Rails[j].Target == i + 1)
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
                cards[i].gameObject.SetActive(pinned[i]);
                rows[i].color = cards[i].color = active ? selected : idle;
                Vector2 point = i == 0 ? state.DronePosition : state.ReserveDronePosition;
                float distance = Vector2.Distance(state.Position, point);
                distances[i].SetText("{0:0} км", distance);
                var stats = i == 0 && patrol == 0 && startingDefense != null ? startingDefense : defense;
                health[i].fillAmount = (float)(i == 0 ? state.DroneHealth : state.ReserveDroneHealth) / stats.armor;
                shields[i].fillAmount = (float)(i == 0 ? state.DroneShield : state.ReserveDroneShield) / Mathf.Max(1, stats.shield);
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
                Vector2 point = rail.Target == 1 ? state.DronePosition : state.ReserveDronePosition;
                bool far = (point - state.Position).sqrMagnitude > config.range * config.range;
                slots[i].color = !available ? Color.gray : rail.Armed ? selected : idle;
                cooldowns[i].fillAmount = rail.Sequence == 0 ? 0f :
                    1f - Mathf.Clamp01(rail.Age / Mathf.Max(config.reload, config.travel));
                string format = !rail.Armed ? "RG {0}   OFF" : rail.Target == 0 ? "RG {0}   WAIT"
                    : far ? "RG {0}   D-{1} FAR" : "RG {0}   D-{1}";
                labels[i].SetText(format, i + 1, rail.Target);
                labels[i].color = rail.Retarget ? Color.yellow : Color.white;
            }
            fire.color = available && state.AutoFire ? selected : idle;
            fireLabel.SetText(state.Protected ? "SAFE ZONE   |   Weapons offline" : !available ? "Crew controls weapons" :
                state.AutoFire ? "Space  Stop all   |   G  Sight" : "Space  Arm all   |   G  Sight");
        }
    }
}
