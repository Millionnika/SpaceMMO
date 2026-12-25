using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class CargoPanel
    {
        private readonly CargoConfig config;
        private readonly GameObject root;
        private RectTransform panel;
        private readonly RectTransform close, fill, inventory, viewport, content, thumb;
        private readonly EquipmentCell[] weapons;
        private readonly Goods goods;
        private readonly Texture railIcon;
        private readonly TMP_Text message;
        private readonly RawImage[] pictures = new RawImage[CargoConfig.MaxSlots];
        private readonly ushort[] shown = new ushort[CargoConfig.MaxSlots];
        public event System.Action<Deal,int,ushort,bool> Requested;
        private readonly System.Collections.Generic.List<EquipmentCell> slots = new();
        private bool docked;
        private readonly TMP_Text wallet, defense, capacity;
        private readonly TMP_Text[] counts;
        private readonly GameObject[] stacks;
        private readonly HullDefinition hull;
        private FlightSnapshot previous;
        private static readonly Color Ink = new Color32(9, 20, 33, 255);
        private static readonly Color Tile = new Color32(22, 43, 61, 255);
        private static readonly Color Cyan = new Color32(86, 228, 223, 255);
        private static readonly Color Muted = new Color32(157, 189, 209, 255);
        public bool Open => root.activeSelf;

        private readonly TMP_FontAsset font;
        private readonly TMP_Text tooltip, performance, equipment, generatorTitle;
        private readonly RectTransform tooltipFrame;
        private readonly EquipmentCell[] modules, generators;
        private readonly Texture[] icons;
        private readonly string[] itemDetails;
        private string currentTip;
        private readonly int generatorSlots;
        private readonly RectTransform preview;
        private readonly Camera camera;
        private readonly Transform model;
        private readonly MeshRenderer[] meshes;
        private readonly RenderTexture texture;
        public event System.Action<int, int> MoveRequested;
        private readonly byte[] displayed = new byte[CargoConfig.MaxSlots];
        private readonly RectTransform[] cells;
        private readonly RectTransform ghost, highlight;
        private readonly RawImage ghostIcon;
        private readonly TMP_Text ghostCount;
        private int source = -1;
        private bool rotating;
        private static readonly Color Edge = new Color32(42, 116, 144, 255);
        private static readonly Color Slot = new Color32(27, 79, 112, 255);

        public CargoPanel(Transform parent, CargoConfig config, HullDefinition hull, Goods goods,
            Transform ship, Texture icon, Texture drive, Texture booster, Texture shield, TMP_FontAsset font, int generatorSlots)
        {
            this.goods = goods;
            railIcon = icon;
            this.font = font;
            this.config = config;
            this.hull = hull;
            root = new GameObject("Ship inventory", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 800);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.GetComponent<Image>().color = new Color(0, .02f, .05f, .76f);
            var window = Box(root.transform, 0, 0, 1160, 680, new Color32(6, 14, 24, 255));
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
            window.anchoredPosition = Vector2.zero;
            panel = window;
            Box(panel, 0, 0, 1160, 3, Cyan);
            close = Frame(1010, 17, 128, 34);
            Center(1010, 17, 128, 34, "Закрыть   Esc", 15, Color.white);
            inventory = panel = Rect(window, 0, 0, 1160, 680);
            Label(24, 10, 520, 46, "ИНВЕНТАРЬ И МОДУЛИ   /   " + hull.displayName, 24, Color.white);
            Frame(22, 68, 260, 550);
            preview = Rect(panel, 30, 78, 244, 122);
            texture = new RenderTexture(512, 256, 24);
            preview.gameObject.AddComponent<RawImage>().texture = texture;
            camera = new GameObject("Hangar preview", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, -900, 0);
            camera.targetTexture = texture;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink;
            camera.orthographic = true;
            camera.farClipPlane = 50;
            model = ContactPreview.CopyModel(ship, camera);
            model.localPosition = Vector3.forward * 20;
            model.localRotation = Quaternion.Euler(0, 78, 0) * Quaternion.Euler(0, 0, -55);
            meshes = model.GetComponentsInChildren<MeshRenderer>();
            FitModel();
            Center(26, 201, 252, 32, hull.displayName, 23, Cyan);
            Center(26, 234, 252, 25, hull.shipClass, 15, Muted);
            Box(panel, 40, 274, 224, 1, Edge);
            performance = Label(40, 286, 234, 100, "", 16, Color.white);
            defense = Label(40, 390, 234, 52, "", 16, Cyan);
            equipment = Label(40, 450, 234, 74, "", 16, Muted);
            Box(panel, 40, 534, 224, 1, Edge);
            wallet = Label(40, 544, 230, 60, "", 16, Color.white);
            this.generatorSlots = generatorSlots;
            icons = new[] { drive, booster, drive, shield };
            itemDetails = new[]
            {
                $"<color=#56E4DF>Двигатель</color>\nМакс. скорость  +{config.speedBonus * SpaceUnits.Metres:0.#} м/с",
                $"<color=#56E4DF>Ускоритель</color>\nУскорение  +{config.accelerationBonus * SpaceUnits.Metres:0.#} м/с²",
                $"<color=#56E4DF>Генератор скорости</color>\nМакс. скорость  +{config.generatorSpeed * SpaceUnits.Metres:0.#} м/с",
                $"<color=#56E4DF>Генератор щита</color>\nЁмкость щита  +{config.generatorShield}"
            };
            Frame(296, 68, 456, 550);
            viewport = Rect(panel, 305, 78, 433, 530);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect(viewport, 0, 0, 433, 530);
            panel = content;
            int y = 0;
            weapons = Section("ОРУЖИЕ", hull.weaponSlots, ref y, out _);
            generators = Section("ГЕНЕРАТОРЫ", generatorSlots, ref y, out generatorTitle);
            modules = Section("МОДУЛИ", hull.specialSlots, ref y, out _);
            Section("РАКЕТОМЁТЫ", hull.missileSlots, ref y, out _);
            Section("УЛУЧШЕНИЯ", hull.upgradeSlots, ref y, out _);
            Section("ТУРЕЛИ", hull.controlledTurrets, ref y, out _);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(y, 530));
            panel = inventory;
            thumb = Box(panel, 741, 78, 4, 530 * 530 / Mathf.Max(y, 530), Cyan);
            thumb.gameObject.SetActive(y > 530);
            Frame(766, 68, 372, 550);
            Label(788, 82, 300, 30, "ГРУЗОВОЙ ОТСЕК", 17, Color.white);
            capacity = Label(788, 350, 332, 32, "", 16, Muted);
            Box(panel, 788, 387, 328, 5, Tile);
            fill = Box(panel, 788, 387, 328, 5, Cyan);
            cells = new RectTransform[config.slots];
            counts = new TMP_Text[config.slots];
            stacks = new GameObject[config.slots];
            for (int i = 0; i < config.slots; i++)
            {
                int x = 789 + i % 6 * 55, yCell = 124 + i / 6 * 55;
                var cell = Box(panel, x, yCell, 50, 50, Slot);
                cells[i] = cell;
                Box(cell, 22, 24, 6, 2, Edge);
                var stack = Box(cell, 0, 0, 50, 50, new Color32(38, 92, 116, 255));
                stacks[i] = stack.gameObject;
                stacks[i].SetActive(false);
                for (int j = 0; j < 3; j++)
                {
                    var plate = Box(stack, 12, 17 - j * 5, 24, 7, j == 2 ? Color.white : Muted);
                    plate.localRotation = Quaternion.Euler(0, 0, -16);
                }
                pictures[i] = Rect(stack, 6, 4, 38, 35).gameObject.AddComponent<RawImage>();
                counts[i] = Label(x + 10, yCell + 29, 39, 19, "", 14, Cyan);
            }
            highlight = Box(panel, 0, 0, 50, 50, new Color(.3f, 1f, .9f, .35f));
            ghost = Object.Instantiate(stacks[0], panel).GetComponent<RectTransform>();
            ghostIcon = ghost.GetChild(3).GetComponent<RawImage>();
            ghostCount = Object.Instantiate(counts[0], ghost);
            ghostCount.rectTransform.anchoredPosition = new Vector2(26, -29);
            message = Label(788, 410, 332, 54, "", 16, Cyan);
            Label(788, 474, 330, 124, "ЛКМ по модулю или оружию в трюме — установить на корабль.\nЛКМ по занятому слоту — снять в трюм.", 16, Muted);
            Center(20, 626, 1120, 42, "Перетаскивайте предметы мышью       /       Колесо  ·  прокрутка слотов       /       I или Esc  ·  закрыть", 16, Muted);

            panel = window;
            tooltipFrame = Frame(0, 0, 302, 151);
            tooltip = Label(0, 0, 276, 129, "", 16, Color.white);
            tooltip.rectTransform.SetParent(tooltipFrame, false);
            tooltip.rectTransform.anchoredPosition = new Vector2(13, -11);
            tooltip.alignment = TextAlignmentOptions.TopLeft;
            SetDocked(false);
            Hide();
        }

        private void FitModel()
        {
            var bounds = new Bounds(model.position, Vector3.zero);
            foreach (var mesh in meshes)
                bounds.Encapsulate(mesh.bounds);
            model.position += camera.transform.position + Vector3.forward * 20 - bounds.center;
            camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / 2) * 1.16f;
        }

        private sealed class EquipmentCell
        {
            public RectTransform Rect;
            public Image Border;
            public RawImage Icon;
            public TMP_Text Badge;
            public string Tip;
        }

        private EquipmentCell MakeCell(int x, int y, int size)
        {
            var border = Box(panel, x, y, size, size, Edge);
            Box(border, 1, 1, size - 2, size - 2, Slot);
            var icon = Rect(border, 3, 3, size - 6, size - 6).gameObject.AddComponent<RawImage>();
            icon.raycastTarget = false;
            var badge = Label(0, 0, size - 6, 16, "", 13, Color.white);
            badge.rectTransform.SetParent(border, false);
            badge.rectTransform.anchoredPosition = new Vector2(3, -size + 17);
            badge.alignment = TextAlignmentOptions.BottomRight;
            return new EquipmentCell { Rect = border, Border = border.GetComponent<Image>(), Icon = icon, Badge = badge };
        }

        private void Paint(EquipmentCell cell, int item, string note, bool available = true, string badge = "")
        {
            cell.Icon.texture = item >= 0 ? icons[item] : null;
            cell.Icon.enabled = cell.Icon.texture != null;
            cell.Icon.color = available ? Color.white : new Color(.65f, .72f, .8f);
            cell.Badge.text = item < 0 ? "" : badge;
            if (cell.Border != null)
                cell.Border.color = item >= 0 ? (item == 0 ? new Color32(80, 168, 255, 255) : new Color32(97, 213, 122, 255)) : Edge;
            cell.Tip = item < 0 ? note : itemDetails[item] + "\n\n" + note;
        }

        private EquipmentCell[] Section(string title, int count, ref int y, out TMP_Text heading)
        {
            heading = null;
            if (count <= 0) return System.Array.Empty<EquipmentCell>();
            Box(content, 0, y, 433, 32, Tile);
            heading = Label(12, y, 409, 32, $"{title}   {count}", 16, Cyan);
            y += 40;
            var group = new EquipmentCell[count];
            for (int i = 0; i < count; i++)
            {
                var cell = MakeCell(8 + i % 8 * 53, y + i / 8 * 53, 47);
                cell.Icon.enabled = false;
                cell.Tip = $"Свободный слот   /   {i + 1}";
                slots.Add(cell);
                group[i] = cell;
            }
            y += ((count + 7) / 8) * 53 + 12;
            return group;
        }

        public void Scroll(Vector2 point, float delta)
        {
            if (delta == 0 || !Hit(viewport, point)) return;
            float limit = content.rect.height - viewport.rect.height;
            if (limit <= 0) return;
            float offset = Mathf.Clamp(content.anchoredPosition.y - Mathf.Sign(delta) * 53, 0, limit);
            content.anchoredPosition = new Vector2(0, offset);
            thumb.anchoredPosition = new Vector2(741, -78 - offset * (530 - thumb.rect.height) / limit);
        }

        private void RefreshYard(FlightSnapshot state)
        {
            bool engine = state.Engine == ModuleState.Installed;
            bool booster = state.Booster == ModuleState.Installed;
            float speedBonus = (engine ? config.speedBonus : 0f) + state.SpeedFitted * config.generatorSpeed;
            float speed = hull.maxSpeed + speedBonus;
            RefreshGenerators(state);
            float accelBonus = booster ? config.accelerationBonus : 0f;
            float acceleration = hull.acceleration + accelBonus;
            int shieldBonus = state.ShieldFitted * config.generatorShield;
            performance.text =
                $"Скорость: {speed * SpaceUnits.Metres:0.#} м/с" + (speedBonus > 0f ? $" <color=#61D57A>(+{speedBonus * SpaceUnits.Metres:0.#})</color>" : "") +
                $"\nУскорение: {acceleration * SpaceUnits.Metres:0.#} м/с²" + (accelBonus > 0f ? $" <color=#61D57A>(+{accelBonus * SpaceUnits.Metres:0.#})</color>" : "") +
                $"\nТорможение: {hull.braking * SpaceUnits.Metres:0.#} м/с²\nПоворот: {hull.turnRate:0.#}°/с";
            equipment.text =
                $"Цели: {hull.maxLockedTargets}  ·  Экипаж: {hull.crewCapacity}\n" +
                $"Модули: {(engine ? 1 : 0) + (booster ? 1 : 0) + state.SpeedFitted + state.ShieldFitted} / {Mathf.Min(2, hull.specialSlots) + generatorSlots}" +
                (shieldBonus > 0 ? $"\nБонус щита: <color=#61D57A>+{shieldBonus}</color>" : "");
        }

        private void RefreshGenerators(FlightSnapshot state)
        {
            const string remove = "<color=#63ECD7>ЛКМ  ·  снять в трюм</color>";
            int used = state.SpeedFitted + state.ShieldFitted;
            if (generatorTitle != null) generatorTitle.text = $"ГЕНЕРАТОРЫ   {used} / {generatorSlots}";
            if (modules.Length > 0) Paint(modules[0], state.Engine == ModuleState.Installed ? 0 : -1,
                state.Engine == ModuleState.Installed ? remove : "Свободный слот двигателя", true, state.Engine == ModuleState.Installed ? "ДВГ" : "");
            if (modules.Length > 1) Paint(modules[1], state.Booster == ModuleState.Installed ? 1 : -1,
                state.Booster == ModuleState.Installed ? remove : "Свободный слот ускорителя", true, state.Booster == ModuleState.Installed ? "УСК" : "");
            for (int i = 0; i < generators.Length; i++)
            {
                int item = GeneratorItem(state, i);
                string tag = item == 2 ? "СКР" : item == 3 ? "ЩИТ" : "";
                Paint(generators[i], item, item >= 0 ? remove : "Общий слот генераторов скорости и щита", true, tag);
            }
            for (int i = 0; i < weapons.Length; i++)
            {
                var cell = weapons[i];
                var item = goods[state.Weapons[i]];
                var gun = item?.weapon;
                cell.Icon.texture = item && item.icon ? item.icon.texture : railIcon;
                cell.Icon.enabled = gun != null;
                if (cell.Border != null)
                    cell.Border.color = gun != null && item != null ? item.RarityColor : Edge;
                if (cell.Badge != null)
                {
                    cell.Badge.text = gun != null ? (gun.kind == WeaponKind.Missile ? "РК" : "ОГН") : "";
                    cell.Badge.rectTransform.anchoredPosition = new Vector2(-1, -cell.Rect.sizeDelta.y + 16);
                }
                string hex = item != null ? ColorUtility.ToHtmlStringRGB(item.RarityColor) : "56E4DF";
                cell.Tip = gun ? $"<color=#{hex}>{item.displayName}</color>\nУрон: {gun.damage}   Точность: {gun.accuracy:P0}\nДальность: {SpaceUnits.Distance(gun.range)}\nПерезарядка: {gun.reload:0.##} с\n\n{remove}" : "Свободный слот оружия";
            }
        }

        private static int GeneratorItem(FlightSnapshot state, int index) =>
            index < state.SpeedFitted ? 2 : index < state.SpeedFitted + state.ShieldFitted ? 3 : -1;

        private static int HitCell(EquipmentCell[] cells, Vector2 point)
        {
            for (int i = 0; i < cells.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cells[i].Rect, point))
                    return i;
            return -1;
        }

        private static bool Hit(RectTransform rect, Vector2 point) =>
            RectTransformUtility.RectangleContainsScreenPoint(rect, point);

        private bool TryEquipmentClick(Vector2 point)
        {
            if (!Hit(viewport, point)) return false;
            int weapon = HitCell(weapons, point);
            if (weapon >= 0 && previous.Weapons[weapon] != 0)
                Requested?.Invoke(Deal.RemoveWeapon, weapon, 0, false);
            int module = HitCell(modules, point);
            if (module == 0 || module == 1) Requested?.Invoke(Deal.RemoveModule, module, 0, false);
            int generator = HitCell(generators, point);
            if (generator >= 0 && GeneratorItem(previous, generator) >= 0)
                Requested?.Invoke(Deal.RemoveModule, GeneratorItem(previous, generator), 0, false);
            return true;
        }

        private void UpdateTooltip(Vector2 point)
        {
            string tip = null;
            if (source < 0 && !rotating)
            {
                if (Hit(viewport, point))
                {
                    foreach (var cell in slots)
                        if (Hit(cell.Rect, point)) { tip = cell.Tip; break; }
                }
                else
                {
                    int index = CellAt(point);
                    if (index >= 0 && shown[index] != 0)
                    {
                        var item = goods[shown[index]];
                        string hex = ColorUtility.ToHtmlStringRGB(item.RarityColor);
                        string rareName = item.rarity switch
                        {
                            ItemRarity.Uncommon => "Необычный",
                            ItemRarity.Rare => "Редкий",
                            ItemRarity.Epic => "Эпический",
                            ItemRarity.Legendary => "Легендарный",
                            _ => "Обычный"
                        };
                        string action = item.slot != ItemSlot.None ? "\n\n<color=#63ECD7>ЛКМ  ·  установить на корабль</color>" : "";
                        tip = $"<color=#{hex}>{item.displayName}</color>  <color=#9DBDD1>[{rareName}]</color>\n{item.description}{action}";
                    }
                }
            }
            tooltipFrame.gameObject.SetActive(tip != null);
            if (tip == null) return;
            if (tip != currentTip)
            {
                tooltip.text = tip;
                currentTip = tip;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, point, null, out var local);
            float x = local.x - panel.rect.xMin + 16;
            float y = panel.rect.yMax - local.y + 16;
            if (x + tooltipFrame.rect.width > panel.rect.width)
                x -= tooltipFrame.rect.width + 32;
            y = Mathf.Min(y, panel.rect.height - tooltipFrame.rect.height);
            tooltipFrame.anchoredPosition = new Vector2(x, -y);
        }

        public void SetDocked(bool active)
        {
            docked = active;
            tooltipFrame.gameObject.SetActive(false);
            previous.Credits = -1;
        }

        private int CellAt(Vector2 point)
        {
            for (int i = 0; i < cells.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cells[i], point))
                    return i;
            return -1;
        }

        private void CancelDrag()
        {
            source = -1;
            ghost.gameObject.SetActive(false);
            highlight.gameObject.SetActive(false);
        }

        public void Pointer(Vector2 point, bool pressed, bool held, Vector2 delta)
        {
            UpdateTooltip(point);
            if (pressed)
            {
                if (TryEquipmentClick(point)) return;
                rotating = RectTransformUtility.RectangleContainsScreenPoint(preview, point);
                int cell = CellAt(point);
                if (cell >= 0 && displayed[cell] > 0)
                {
                    source = cell;
                    for (int j = 0; j < 3; j++) ghost.GetChild(j).gameObject.SetActive(pictures[cell].texture == null);
                    var picture = ghostIcon;
                    picture.texture = pictures[cell].texture;
                    picture.enabled = picture.texture != null;
                    ghostCount.text = counts[cell].text;
                    ghost.gameObject.SetActive(true);
                }
            }
            if (source >= 0)
            {
                int target = CellAt(point);
                if (!held)
                {
                    if (target >= 0 && target != source)
                        MoveRequested?.Invoke(source, target);
                    else if (target == source && shown[source] != 0 && goods[shown[source]].slot != ItemSlot.None)
                        Requested?.Invoke(Deal.Install, source, shown[source], false);
                    CancelDrag();
                    return;
                }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, point, null, out var local);
                ghost.localPosition = local + new Vector2(9, -9);
                bool valid = target >= 0 && target != source;
                highlight.gameObject.SetActive(valid);
                if (valid) highlight.anchoredPosition = cells[target].anchoredPosition;
                return;
            }
            if (!held) rotating = false;
            if (rotating && delta != Vector2.zero)
            {
                model.Rotate(delta.y * .45f, -delta.x * .45f, 0, Space.World);
                FitModel();
            }
        }

        public void Dispose()
        {
            if (camera != null) Object.Destroy(camera.gameObject);
            Object.Destroy(texture);
        }

        private RectTransform Frame(int x, int y, int w, int h)
        {
            var border = Box(panel, x, y, w, h, Edge);
            Box(border, 2, 2, w - 4, h - 4, Ink);
            return border;
        }

        private void Center(int x, int y, int w, int h, string text, int size, Color color) =>
            Label(x, y, w, h, text, size, color).alignment = TextAlignmentOptions.Center;

        public void Show(FlightSnapshot state)
        {
            Hide();
            root.SetActive(true);
            camera.enabled = true;
            previous.Credits = previous.CargoUsed = previous.ShipArmor = previous.Revision = -1;
            message.text = "";
            Refresh(state);
        }

        public void Refresh(FlightSnapshot state)
        {
            if (state.Weapons == null) return;
            if (previous.Revision != state.Revision || previous.Credits != state.Credits)
            {
                RefreshYard(state);
                if (previous.Revision >= 0) message.text = DockPanel.Feedback(state.Result);
                wallet.text = $"<color=#56E4DF>Кредиты</color>  {state.Credits:N0}\n<color=#FFCE71>Золото</color>  {state.Gold:N0}     Опыт  {state.Experience:N0}";
            }
            if (previous.ShipArmor != state.ShipArmor || previous.ShipShield != state.ShipShield || previous.MaxShipShield != state.MaxShipShield)
                defense.text = $"Щит: {state.ShipShield} / {state.MaxShipShield}\nБроня: {state.ShipArmor} / {hull.armor}";
            if (previous.CargoUsed != state.CargoUsed)
            {
                bool full = state.CargoUsed >= config.Capacity;
                capacity.text = (full ? "<color=#FFCE71>ЗАПОЛНЕНО    </color>" : "") + $"Грузовой отсек    {state.CargoUsed} / {config.Capacity}";
                fill.localScale = new Vector3((float)state.CargoUsed / Mathf.Max(1, config.Capacity), 1, 1);
            }
            previous = state;
            RefreshCargo(state);
        }

        private void RefreshCargo(FlightSnapshot state)
        {
            for (int i = 0; i < stacks.Length; i++)
            {
                byte n = state.CargoSlots?[i] ?? 0;
                ushort code = state.Items[i];
                if (displayed[i] == n && shown[i] == code) continue;
                shown[i] = code;
                var item = goods[code];
                Texture image = item && item.icon ? item.icon.texture : item?.slot switch
                {
                    ItemSlot.Weapon => railIcon, ItemSlot.Engine => icons[0], ItemSlot.Booster => icons[1],
                    ItemSlot.General => icons[2], ItemSlot.Shield => icons[3], _ => null
                };
                pictures[i].texture = image;
                pictures[i].enabled = image != null;
                for (int j = 0; j < 3; j++) stacks[i].transform.GetChild(j).gameObject.SetActive(image == null);
                if (stacks[i].TryGetComponent<Image>(out var cellBg))
                    cellBg.color = item != null && item.slot != ItemSlot.None
                        ? Color.Lerp(new Color32(30, 74, 98, 255), item.RarityColor, 0.28f)
                        : new Color32(38, 92, 116, 255);
                if (source == i) CancelDrag();
                displayed[i] = n;
                stacks[i].SetActive(n > 0);
                counts[i].text = n > 0 ? $"x{n}" : "";
            }
        }

        public bool CloseHit(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(close, point);
        public void Hide()
        {
            CancelDrag();
            rotating = false;
            tooltipFrame.gameObject.SetActive(false);
            camera.enabled = false;
            root.SetActive(false);
        }

        private TMP_Text Label(int x, int y, int w, int h, string text, int size, Color color)
        {
            var label = Rect(panel, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Box(Transform parent, int x, int y, int w, int h, Color color)
        {
            var rect = Rect(parent, x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        private static RectTransform Rect(Transform parent, int x, int y, int w, int h)
        {
            var rect = new GameObject("Inventory element", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
