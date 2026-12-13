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
        [SerializeField] private Image fire;
        [SerializeField] private TMP_Text fireLabel;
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

        internal void Render(FlightSnapshot state, byte target, bool seated, bool sight, bool gunner, int maxHealth)
        {
            bool visible = seated && !sight;
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
            if (!seated)
                pinned[0] = pinned[1] = false;
            if (!visible)
                return;

            for (int i = 0; i < 2; i++)
            {
                bool active = target == i + 1;
                pinned[i] |= active;
                cards[i].gameObject.SetActive(pinned[i]);
                rows[i].color = cards[i].color = active ? selected : idle;
                Vector2 point = i == 0 ? state.DronePosition : state.ReserveDronePosition;
                float distance = Vector2.Distance(state.Position, point);
                distances[i].SetText("{0:0} m", distance);
                health[i].fillAmount = (float)(i == 0 ? state.DroneHealth : state.ReserveDroneHealth) / maxHealth;
            }

            bool available = gunner || state.Gunner == FlightAuthority.NoPilot;
            fire.color = available && state.AutoFire ? selected : idle;
            if (!available)
                fireLabel.SetText("Crew controls weapons");
            else if (state.AutoFire && state.WeaponTarget != 0)
                fireLabel.SetText("Auto  D-{0}    |    G  Sight", state.WeaponTarget);
            else if (state.AutoFire)
                fireLabel.SetText("Auto: select target    |    G  Sight");
            else
                fireLabel.SetText("Space  Auto-fire    |    G  Sight");
        }
    }
}
