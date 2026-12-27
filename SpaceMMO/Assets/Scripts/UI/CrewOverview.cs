using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    public sealed partial class CrewOverview : MonoBehaviour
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
        private int[] lastRowKm;
        private enum SlotStatus { Unknown, Empty, Off, Waiting, Far, Player, Mob }
        private (SlotStatus status, int row)[] lastSlots;
        private static readonly string[] ModuleTags = { "ДВГ", "УСК", "СКР", "ЩИТ" };
        private readonly int[] lastModules = new int[4];
        private string lastFireText = string.Empty;
        private RectTransform overviewPanel;
        private int scroll;
        private Vector2 origin;
        private TargetPortrait[] portraits;
        private TargetPortrait objectPortrait;
        private Image objectCard;
        private SectorPoint inspected;
        private TargetPortrait peerPortrait;
        private Image peerCard;
        private PrototypeNetwork.PeerShip peer;

        internal bool OnPeerCard(Vector2 cursor) => peerCard && peerCard.gameObject.activeSelf && Contains(peerCard,cursor);

        internal void ShowPeer(PrototypeNetwork.PeerShip value, string nickname, Sprite icon)
        {
            if (value.Id != 0 && value.Id != peer.Id)
            {
                inspected = null;
                peerPortrait.Set(nickname,icon);
            }
            peer = value;
        }
        private RectTransform modulesStrip;
        private Image modulesBg;
        private Image[] modulesBorders;
        private TMP_Text modulesTitle;
        private Image[] modulePips;
        private TMP_Text[] modulePipLabels;
        private float modulesHover;
        public System.Action OnModulesClicked;

        internal bool DismissObject(Vector2 cursor)
        {
            if (objectCard.gameObject.activeSelf && Contains(objectCard,cursor))
            {
                inspected = null;
                return true;
            }
            return false;
        }

        internal bool Inspect(SectorDefinition sector, Camera camera, Vector2 cursor)
        {
            var ray = camera.ScreenPointToRay(cursor);
            if (!new Plane(Vector3.up,0).Raycast(ray,out var enter)) return false;
            var world = ray.GetPoint(enter);
            foreach (var point in sector.points)
            {
                if (!point.definition && !point.IsDock) continue;
                if (point.definition && point.definition.backdrop) continue;
                float radius = point.definition ? Mathf.Max(point.definition.selectionRadius, point.definition.radius) : point.dock*.5f;
                if (!point.Contains(new Vector2(world.x,world.z),radius)) continue;
                Inspect(point);
                return true;
            }
            return false;
        }

        internal void Configure(DefenseConfig[] groups, DefenseConfig first, string title, TMP_FontAsset font, Sprite firstIcon, SpawnLayout layout)
        {
            int count = groups.Length * 2;
            contactNames = new string[count];
            stats = new DefenseConfig[count];
            masks = new int[count];
            pinned = new bool[count];
            previousIds = new uint[count];
            lastRowKm = new int[count];
            for (int k = 0; k < count; k++) lastRowKm[k] = -1;

            // Компактная панель «ОБЗОР» справа под камерой выбранного контакта (как в EVE).
            var existingOv = transform.Find("Overview Panel") as RectTransform;
            overviewPanel = existingOv != null ? existingOv : EveUi.Box(transform, "Overview Panel", new Vector2(-128f, -268f), new Vector2(232f, 244f), EveUi.PanelBg).rectTransform;
            overviewPanel.anchorMin = overviewPanel.anchorMax = new Vector2(1f, 1f);
            overviewPanel.pivot = new Vector2(.5f, .5f);
            if (existingOv == null)
            {
                overviewPanel.anchoredPosition = new Vector2(-128f, -268f);
                overviewPanel.sizeDelta = new Vector2(232f, 244f);
                EveUi.AddBorder(overviewPanel, EveUi.BorderIdle, 1.5f);
                var ovHdr = EveUi.Box(overviewPanel, "Header", new Vector2(0f, 110f), new Vector2(232f, 24f), EveUi.HeaderBg);
                EveUi.Text(ovHdr.transform, font, "ОБЗОР", new Vector2(10f, 0f), new Vector2(210f, 20f), 12f, Color.white, TextAlignmentOptions.Left);
                EveUi.Box(overviewPanel, "Cols", new Vector2(0f, 89f), new Vector2(232f, 18f), EveUi.SubHeaderBg);
                EveUi.Text(overviewPanel, font, "КОНТАКТ<pos=155>ДИСТ.", new Vector2(10f, 89f), new Vector2(212f, 16f), 10.5f, EveUi.Muted, TextAlignmentOptions.Left);
            }
            var listHost = overviewPanel.Find("Rows Clip") as RectTransform ?? EveUi.Rect(overviewPanel, "Rows Clip", new Vector2(0f, -15f), new Vector2(224f, 186f));
            if (listHost.GetComponent<RectMask2D>() == null) listHost.gameObject.AddComponent<RectMask2D>();
            origin = new Vector2(0f, 79f);
            BuildFilters(font);

            // Камера/превью выбранной цели — ВСЕГДА ВВЕРХУ над панелью ОБЗОР!
            if (Preview != null && Preview.panel != null)
            {
                Preview.panel.anchorMin = Preview.panel.anchorMax = new Vector2(1f, 1f);
                Preview.panel.pivot = new Vector2(1f, 1f);
                Preview.panel.anchoredPosition = new Vector2(-12f, -12f);
                Preview.panel.sizeDelta = new Vector2(232f, 128f);
                EveUi.AddBorder(Preview.panel, EveUi.BorderIdle, 1.4f);
                Preview.panel.SetAsLastSibling();
            }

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
                    rows[i] = Instantiate(rows[1], listHost, false);
                    cards[i] = Instantiate(cards[1], cards[1].transform.parent, false);
                    distances[i] = rows[i].transform.Find("Distance").GetComponent<TMP_Text>();
                    assignments[i] = cards[i].transform.Find("Assigned rails").GetComponent<TMP_Text>();
                    foreach (var image in cards[i].GetComponentsInChildren<Image>(true))
                    {
                        if (image.name == "Armor") health[i] = image;
                        if (image.name == "Shield") shields[i] = image;
                    }
                }
                else
                {
                    rows[i].transform.SetParent(listHost, false);
                }
                var rt = rows[i].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(216f, 22f);
                var distRt = distances[i].rectTransform;
                distRt.anchoredPosition = new Vector2(72f, 0f);
                distRt.sizeDelta = new Vector2(60f, 20f);
                var dotTr = rows[i].transform.Find("Type") as RectTransform;
                if (dotTr != null && dotTr.TryGetComponent<Image>(out var icon))
                {
                    dotTr.anchoredPosition = new Vector2(-94f, 0f);
                    dotTr.sizeDelta = new Vector2(12f, 12f);
                    dotTr.localRotation = Quaternion.identity;
                    icon.type = Image.Type.Simple;
                    icon.sprite = ShipIcon(layout.Cards[i] ? layout.Cards[i].shipClass : "Дрон");
                    icon.color = MobIconColor;
                }
                stats[i] = layout.Stats[i] ?? (i == 0 && first != null ? first : groups[i / 2]);
                masks[i] = -1;
                int third = Mathf.Max(1, count / 3);
                string type = i < third ? "Drone" : i < third * 2 ? "Escort" : "Heavy";
                string name = contactNames[i] = layout.Cards[i] ? layout.Cards[i].displayName : i == 0 && first != null ? title : type + " D-" + (i + 1);
                cards[i].rectTransform.localScale = Vector3.one * .64f;
                SetName(rows[i], name, font);
                rows[i].gameObject.SetActive(false);
            }
            portraits = new TargetPortrait[count];
            for (int i=0; i<count; i++)
            {
                portraits[i] = new TargetPortrait(cards[i],font,assignments[i]);
                portraits[i].Set(contactNames[i],layout.Cards[i] ? layout.Cards[i].icon : i==0 ? firstIcon : null);
            }
            objectCard = new GameObject("Object portrait",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            objectCard.transform.SetParent(cards[0].transform.parent,false);
            objectCard.rectTransform.anchorMin = objectCard.rectTransform.anchorMax = new Vector2(1f, 1f);
            objectCard.rectTransform.localScale = Vector3.one * .64f;
            objectPortrait = new TargetPortrait(objectCard,font,null);
            objectCard.gameObject.SetActive(false);
            peerCard = new GameObject("Pilot portrait",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            peerCard.transform.SetParent(objectCard.transform.parent,false);
            peerPortrait = new TargetPortrait(peerCard,font,null,true);
            peerCard.rectTransform.anchorMin = peerCard.rectTransform.anchorMax = Vector2.one;
            peerCard.rectTransform.anchoredPosition = new Vector2(-292f,-64f);
            peerCard.gameObject.SetActive(false);
        }

        private static void SetName(Image panel, string title, TMP_FontAsset font)
        {
            foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!label.name.Contains("D-")) continue;
                if (font != null) label.font = font;
                label.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
                label.rectTransform.sizeDelta = new Vector2(130f, 20f);
                label.alignment = TextAlignmentOptions.Left;
                label.enableAutoSizing = true;
                label.fontSizeMax = 11.5f;
                label.fontSizeMin = 8f;
                label.text = title;
            }
        }

        internal bool ContainsPanel(Vector2 cursor) =>
            (overviewPanel != null && overviewPanel.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(overviewPanel, cursor))
            || (Preview != null && Preview.Contains(cursor));

        internal void Scroll(Vector2 cursor, float wheel)
        {
            if (ContainsPanel(cursor)) scroll += wheel < 0 ? 1 : -1;
        }

        internal string ContactName(int target) => target == 0 ? string.Empty : contactNames[target - 1];

        private string[] numbers;

        private float[] slotHover;
        private float fireHover;

        internal void ConfigureWeapons(int count, TMP_FontAsset font = null)
        {
            int original = slots.Length;
            for (int i = count; i < original; i++) slots[i].gameObject.SetActive(false);
            System.Array.Resize(ref slots, count);
            System.Array.Resize(ref cooldowns, count);
            System.Array.Resize(ref labels, count);
            numbers = new string[count];
            slotHover = new float[count];
            lastSlots = new (SlotStatus, int)[count];
            for (int i = 0; i < count; i++)
            {
                if (i >= original)
                {
                    slots[i] = Instantiate(slots[0], slots[0].transform.parent, false);
                    labels[i] = slots[i].GetComponentInChildren<TMP_Text>(true);
                    cooldowns[i] = slots[i].transform.Find("Reload").GetComponent<Image>();
                }
                EveUi.AddBorder(slots[i].rectTransform, EveUi.BorderIdle, 1.2f);
                numbers[i] = (i + 1) + " ";
                int col = i % 4;
                int rowIdx = i / 4;
                slots[i].rectTransform.sizeDelta = new Vector2(54f, 44f);
                slots[i].rectTransform.anchoredPosition = new Vector2(34f + col * 58f, 60f + rowIdx * 48f);
                if (cooldowns[i])
                {
                    cooldowns[i].rectTransform.anchoredPosition = new Vector2(-17f, 0f);
                    cooldowns[i].rectTransform.sizeDelta = new Vector2(12f, 12f);
                }
                if (labels[i])
                {
                    labels[i].rectTransform.anchoredPosition = new Vector2(8f, 0f);
                    labels[i].rectTransform.sizeDelta = new Vector2(36f, 34f);
                    labels[i].alignment = TextAlignmentOptions.Left;
                    labels[i].fontSize = 9.5f;
                    labels[i].enableAutoSizing = true;
                    labels[i].fontSizeMax = 9.5f;
                    labels[i].fontSizeMin = 7.5f;
                    labels[i].textWrappingMode = TextWrappingModes.NoWrap;
                }
            }
            // Компактная кнопка AUTO в стиле EVE справа от слотов оружия.
            fire.rectTransform.sizeDelta = new Vector2(50f, 44f);
            fire.rectTransform.anchoredPosition = new Vector2(268f, 60f);
            fireLabel.fontSize = 10f;
            fireLabel.alignment = TextAlignmentOptions.Center;
            EveUi.AddBorder(fire.rectTransform, EveUi.BorderIdle, 1.2f);

            EnsureModulesStrip(fire.transform.parent, font);
        }

        private void EnsureModulesStrip(Transform parent, TMP_FontAsset font)
        {
            if (modulesStrip != null || parent == null) return;
            modulesBg = EveUi.Box(parent, "Modules Strip", new Vector2(368f, 60f), new Vector2(138f, 44f), EveUi.PanelBg, true);
            modulesStrip = modulesBg.rectTransform;
            modulesStrip.anchorMin = fire.rectTransform.anchorMin;
            modulesStrip.anchorMax = fire.rectTransform.anchorMax;
            modulesStrip.pivot = fire.rectTransform.pivot;
            modulesStrip.anchoredPosition = new Vector2(fire.rectTransform.anchoredPosition.x + 98f, fire.rectTransform.anchoredPosition.y);
            modulesBorders = EveUi.AddBorder(modulesStrip, EveUi.BorderIdle, 1.2f);
            modulesTitle = EveUi.Text(modulesStrip, font, "МОДУЛИ [I]", new Vector2(0f, 13f), new Vector2(130f, 14f), 9f, EveUi.Accent);

            modulePips = new Image[4];
            modulePipLabels = new TMP_Text[4];
            System.Array.Fill(lastModules, -1);
            for (int i = 0; i < 4; i++)
            {
                var pip = EveUi.Box(modulesStrip, "ModPip_" + i, new Vector2(-46.5f + i * 31f, -6f), new Vector2(28f, 20f), EveUi.ButtonDisabled);
                EveUi.AddBorder(pip.rectTransform, EveUi.BorderIdle, 1f);
                modulePips[i] = pip;
                modulePipLabels[i] = EveUi.Text(pip.transform, font, ModuleTags[i], Vector2.zero, new Vector2(26f, 16f), 8f, EveUi.Muted);
            }
        }

        internal bool ContainsModules(Vector2 cursor) =>
            modulesStrip != null && modulesStrip.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(modulesStrip, cursor);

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

        private void UpdateModule(int i, int count)
        {
            if (lastModules[i] == count) return;
            lastModules[i] = count;
            modulePips[i].color = count > 0 ? selected : EveUi.ButtonDisabled;
            modulePipLabels[i].color = count > 0 ? EveUi.Accent : EveUi.Muted;
            modulePipLabels[i].text = count <= 1 ? ModuleTags[i] : i == 2 ? $"СК{count}" : $"ЩТ{count}";
        }

        private void SetSlotLabel(int i, SlotStatus status, int row = 0)
        {
            if (lastSlots[i] == (status, row)) return;
            lastSlots[i] = (status, row);
            labels[i].text = status switch
            {
                SlotStatus.Empty => $"RG {i + 1}   EMPTY",
                SlotStatus.Off => $"RG {i + 1} OFF",
                SlotStatus.Waiting => $"RG {i + 1} WAIT",
                SlotStatus.Far => $"RG {i + 1} FAR",
                SlotStatus.Player => $"RG {i + 1} PvP",
                _ => $"RG {i + 1} D-{row}"
            };
        }

        internal void Render(FlightSnapshot state, int target, bool seated, bool sight, bool gunner, SectorContactsView contacts, RailgunConfig[] configs)
        {
            bool visible = seated && !sight;
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
            if (!seated)
            {
                inspected = null;
                System.Array.Clear(pinned, 0, pinned.Length);
            }
            if (!visible)
                return;

            if (!overviewPanel.gameObject.activeSelf) overviewPanel.gameObject.SetActive(true);
            for (int i = 0; i < rows.Length; i++)
            {
                uint id = contacts.At((i + 1));
                if (previousIds[i] != id)
                {
                    pinned[i] = false;
                    previousIds[i] = id;
                    lastRowKm[i] = -1;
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
                if (cards[i].gameObject.activeSelf != showCard) cards[i].gameObject.SetActive(showCard);
                rows[i].color = active ? selected : idle;
                if (id == 0)
                {
                    rows[i].gameObject.SetActive(false);
                    continue;
                }
                ref var mob = ref state.Contacts.Mobs[i];
                float kmFloat = Vector2.Distance(state.Position, mob.Position);
                int kmInt = Mathf.RoundToInt(kmFloat * SpaceUnits.Metres);
                if (lastRowKm[i] != kmInt)
                {
                    lastRowKm[i] = kmInt;
                    SpaceUnits.SetDistance(distances[i], kmFloat);
                }
                if (showCard) portraits[i].Draw(kmFloat,active,
                    (float)mob.Shield / Mathf.Max(1,stats[i].shield),(float)mob.Armor / stats[i].armor);
            }

            DrawList(state, contacts);
            // Цели по горизонту (как в EVE): максимум 8 целей (4 верхний ряд + 4 нижний ряд).
            const int MaxLockedCards = 8;
            int card = 0;
            peerCard.gameObject.SetActive(peer.Id != 0);
            if (peer.Id != 0)
            {
                peerPortrait.Draw(Vector2.Distance(state.Position,peer.Position),true,peer.Shield,peer.Armor);
                card++;
            }
            objectCard.gameObject.SetActive(inspected != null);
            if (inspected != null)
            {
                objectCard.rectTransform.anchorMin = objectCard.rectTransform.anchorMax = new Vector2(1f, 1f);
                objectCard.rectTransform.anchoredPosition = new Vector2(-292f, -64f);
                objectPortrait.Draw(Vector2.Distance(state.Position,inspected.position),false,1,1);
                card++;
            }
            for (int i = 0; i < cards.Length; i++)
            {
                if (!cards[i].gameObject.activeSelf) continue;
                if (card >= MaxLockedCards)
                {
                    cards[i].gameObject.SetActive(false);
                    continue;
                }
                cards[i].rectTransform.anchorMin = cards[i].rectTransform.anchorMax = new Vector2(1f, 1f);
                int col = card % 4;
                int rowSlot = card / 4;
                cards[i].rectTransform.anchoredPosition = new Vector2(-292f - col * 82f, -64f - rowSlot * 90f);
                card++;
            }

            Vector2 cursor = UnityEngine.InputSystem.Mouse.current != null
                ? UnityEngine.InputSystem.Mouse.current.position.ReadValue()
                : Vector2.negativeInfinity;
            bool canUse = gunner || state.Gunner == FlightAuthority.NoPilot;
            bool available = !state.Protected && canUse;
            for (int i = 0; i < slots.Length; i++)
            {
                var rail = state.Rails[i];
                var config = configs[i];
                if (config == null)
                {
                    slots[i].color = Color.gray;
                    cooldowns[i].fillAmount = 0f;
                    SetSlotLabel(i, SlotStatus.Empty);
                    continue;
                }
                int row = state.Contacts.Row(rail.Target);
                Vector2 point = row == 0 ? state.Position : state.Contacts.Mobs[row - 1].Position;
                if (row == 0 && rail.Target != 0 && peer.Id == rail.Target) point = peer.Position;
                bool far = (point - state.Position).sqrMagnitude > config.range * config.range;
                bool hover = available && Contains(slots[i], cursor);
                float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
                slotHover[i] = Mathf.Lerp(slotHover[i], hover ? 1f : 0f, k);
                Color baseSlot = !available ? Color.gray : rail.Armed ? selected : idle;
                slots[i].color = Color.Lerp(baseSlot, EveUi.ButtonHover, slotHover[i] * .65f);
                slots[i].rectTransform.localScale = Vector3.one * (1f + slotHover[i] * .04f);
                cooldowns[i].fillAmount = rail.Sequence == 0 ? 0f :
                    1f - Mathf.Clamp01(rail.Age / Mathf.Max(config.reload, config.travel));
                var status = !rail.Armed ? SlotStatus.Off : rail.Target == 0 ? SlotStatus.Waiting
                    : far ? SlotStatus.Far : row == 0 ? SlotStatus.Player : SlotStatus.Mob;
                SetSlotLabel(i, status, status == SlotStatus.Mob ? row : 0);
                labels[i].color = rail.Retarget ? Color.yellow : Color.white;
            }
            bool overFire = canUse && Contains(fire, cursor);
            fireHover = Mathf.Lerp(fireHover, overFire ? 1f : 0f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            fire.color = Color.Lerp(canUse && state.AutoFire ? selected : idle, EveUi.ButtonHover, fireHover * .65f);
            fire.rectTransform.localScale = Vector3.one * (1f + fireHover * .03f);
            string fireText = !canUse ? "GUN\nLOCK" :
                state.Protected ? (state.AutoFire ? "<color=#63ECD7>SAFE</color>\nAUTO" : "SAFE\nOFF") :
                state.AutoFire ? "<color=#63ECD7>AUTO</color>\nВКЛ" : "AUTO\nВЫКЛ";
            if (lastFireText != fireText)
            {
                lastFireText = fireText;
                fireLabel.text = fireText;
            }
            if (modulesStrip != null)
            {
                bool overMod = ContainsModules(cursor);
                bool pressedMod = UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true;
                EveUi.AnimateButton(modulesStrip, modulesBg, modulesBorders, modulesTitle, overMod, pressedMod, true, false, ref modulesHover);
                UpdateModule(0, state.Engine == ModuleState.Installed ? 1 : 0);
                UpdateModule(1, state.Booster == ModuleState.Installed ? 1 : 0);
                UpdateModule(2, state.SpeedFitted);
                UpdateModule(3, state.ShieldFitted);
                if (overMod && UnityEngine.InputSystem.Mouse.current?.leftButton.wasPressedThisFrame == true)
                    OnModulesClicked?.Invoke();
            }
        }
    }
}
