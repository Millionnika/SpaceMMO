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
        private readonly EquipmentCell[] stock = new EquipmentCell[4];
        private readonly System.Collections.Generic.List<EquipmentCell> slots = new();
        private readonly TMP_Text tradeWallet, manifest;
        private bool docked;
        public bool Trading => store.gameObject.activeSelf;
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
        private readonly TMP_Text tooltip, performance, equipment, repair, generatorTitle;
        private readonly RectTransform tooltipFrame;
        private readonly EquipmentCell[] modules, generators;
        private readonly EquipmentCell[] offers = new EquipmentCell[4];
        private readonly Texture[] icons;
        private readonly string[] itemDetails;
        private string currentTip;
        private readonly int generatorSlots;
        public event System.Action<bool, int> GeneratorRequested;
        public event System.Action<YardAction> ServiceRequested;
        private readonly RectTransform store;
        private bool canBuyOne, canBuyFive;
        private readonly TMP_Text sell, buyOne, buyFive, depart, status;
        public event System.Action<int> BuyRequested;
        public event System.Action SellRequested, DepartRequested;
        private readonly RectTransform preview;
        private readonly Camera camera;
        private readonly Transform model;
        private readonly MeshRenderer[] meshes;
        private readonly RenderTexture texture;
        public event System.Action<int, int> MoveRequested;
        private readonly byte[] displayed = new byte[CargoConfig.MaxSlots];
        private readonly RectTransform[] cells;
        private readonly RectTransform ghost, highlight;
        private readonly TMP_Text ghostCount;
        private int source = -1;
        private bool rotating;
        private static readonly Color Edge = new Color32(42, 116, 144, 255);
        private static readonly Color Slot = new Color32(27, 79, 112, 255);

        public CargoPanel(Transform parent, CargoConfig config, HullDefinition hull, RailgunConfig[] guns, ItemDefinition[] items,
            Transform ship, Texture icon, Texture drive, Texture booster, Texture shield, TMP_FontAsset font, int generatorSlots)
        {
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
            Label(24, 10, 450, 46, "ИНВЕНТАРЬ   /   " + hull.displayName, 24, Color.white);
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
                $"<color=#56E4DF>Двигатель</color>\nМакс. скорость  +{config.speedBonus:0.#} км/с",
                $"<color=#56E4DF>Ускоритель</color>\nУскорение  +{config.accelerationBonus:0.#} км/с²",
                $"<color=#56E4DF>Генератор скорости</color>\nМакс. скорость  +{config.generatorSpeed:0.#} км/с",
                $"<color=#56E4DF>Генератор щита</color>\nЁмкость щита  +{config.generatorShield}"
            };
            Frame(296, 68, 456, 550);
            viewport = Rect(panel, 305, 78, 433, 530);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect(viewport, 0, 0, 433, 530);
            panel = content;
            int y = 0;
            var weapons = Section("ОРУЖИЕ", hull.weaponSlots, ref y, out _);
            for (int i = 0; i < weapons.Length; i++)
            {
                if (i >= guns.Length || guns[i] == null) continue;
                var gun = guns[i];
                var item = items != null && i < items.Length ? items[i] : null;
                string name = item != null && !string.IsNullOrWhiteSpace(item.displayName) ? item.displayName : "Рельсотрон М";
                Sprite spriteIcon = item != null ? item.icon : null;
                bool canUseSprite = spriteIcon != null && !spriteIcon.packed;
                Texture weaponIcon = canUseSprite ? spriteIcon.texture : icon;
                weapons[i].Icon.texture = weaponIcon;
                weapons[i].Icon.enabled = weaponIcon != null;
                if (canUseSprite)
                {
                    UnityEngine.Rect sprite = spriteIcon.rect;
                    weapons[i].Icon.uvRect = new UnityEngine.Rect(sprite.x / weaponIcon.width, sprite.y / weaponIcon.height,
                        sprite.width / weaponIcon.width, sprite.height / weaponIcon.height);
                }
                weapons[i].Tip = $"<color=#56E4DF>{name}   /   {i+1:00}</color>\n\nУрон: {gun.damage}\nДальность: {gun.range:0.##} км\nПерезарядка: {gun.reload:0.##} с\nТочность: {gun.accuracy:P0}";
            }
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
                counts[i] = Label(x + 10, yCell + 29, 39, 19, "", 14, Cyan);
            }
            highlight = Box(panel, 0, 0, 50, 50, new Color(.3f, 1f, .9f, .35f));
            ghost = Object.Instantiate(stacks[0], panel).GetComponent<RectTransform>();
            ghostCount = Object.Instantiate(counts[0], ghost);
            ghostCount.rectTransform.anchoredPosition = new Vector2(26, -29);
            Label(788, 425, 330, 30, "ЗАПАСНОЕ ОСНАЩЕНИЕ", 17, Color.white);
            for (int i = 0; i < stock.Length; i++)
                stock[i] = MakeCell(789 + i * 55, 472, 50);
            Label(788, 540, 332, 56, "Снимать и устанавливать модули\nможно на верфи.", 15, Muted);
            Center(20, 626, 1120, 42, "ЛКМ  ·  перетащить груз или вращать корабль       /       Колесо  ·  прокрутить оснащение       /       I  ·  закрыть", 16, Muted);

            store = panel = Rect(window, 0, 0, 1160, 680);
            Label(24, 10, 600, 46, "ТОРГОВЛЯ   /   АСТЕР", 24, Color.white);
            tradeWallet = Label(665, 12, 340, 42, "", 17, Cyan);
            Frame(22, 68, 550, 550);
            Frame(588, 68, 550, 550);
            Label(48, 90, 490, 34, "ВАШ ГРУЗ   /   " + hull.displayName, 19, Cyan);
            manifest = Label(48, 142, 492, 105, "", 18, Color.white);
            sell = StoreRow(262, 494, 34, Slot);
            Label(48, 356, 490, 32, "ОБСЛУЖИВАНИЕ", 17, Muted);
            repair = StoreRow(406, 494, 34, Tile);
            depart = StoreRow(542, 494, 34, Tile);
            depart.text = "Отстыковаться   [B]";
            Label(614, 90, 490, 34, "ТОВАРЫ СТАНЦИИ", 19, Cyan);
            Label(614, 150, 490, 38, "Лом", 19, Color.white);
            status = StoreRow(200, 494, 600, Ink);
            buyOne = StoreRow(262, 240, 600, Slot);
            buyFive = StoreRow(262, 240, 854, Slot);
            Label(614, 356, 490, 32, "ОСНАЩЕНИЕ ВЕРФИ", 17, Muted);
            for (int i = 0; i < offers.Length; i++)
                offers[i] = MakeCell(615 + i * 85, 406, 72);
            Label(614, 492, 498, 80, "ЛКМ  ·  купить и установить.\nСначала используются запасы корабля.", 16, Muted);
            Center(20, 626, 1120, 42, "I  ·  инвентарь         /         K  ·  закрыть торговлю", 16, Muted);
            store.gameObject.SetActive(false);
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
            return new EquipmentCell { Rect = border, Icon = icon, Badge = badge };
        }

        private void Paint(EquipmentCell cell, int item, string note, bool available = true, string badge = "")
        {
            cell.Icon.texture = item >= 0 ? icons[item] : null;
            cell.Icon.enabled = cell.Icon.texture != null;
            cell.Icon.color = available ? Color.white : new Color(.65f, .72f, .8f);
            cell.Badge.text = item < 0 ? "" : badge;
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
            if (Trading || delta == 0 || !Hit(viewport, point)) return;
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
            float speed = hull.maxSpeed + (engine ? config.speedBonus : 0f) + state.SpeedFitted * config.generatorSpeed;
            RefreshGenerators(state);
            float acceleration = hull.acceleration + (booster ? config.accelerationBonus : 0f);
            performance.text = $"Скорость: {speed:0.#} км/с\nУскорение: {acceleration:0.#} км/с²\nТорможение: {hull.braking:0.#} км/с²\nПоворот: {hull.turnRate:0.#}°/с";
            equipment.text = $"Захват целей: {hull.maxLockedTargets}\nЭкипаж: {hull.crewCapacity}\nБазовый щит: {hull.shield}";
            if (!Trading) return;
            int cost = (hull.armor - state.ShipArmor) * config.repairPerPoint;
            repair.color = cost > 0 && state.Credits >= cost ? Cyan : Muted;
            repair.text = cost == 0 ? "Броня полностью восстановлена" :
                state.Credits < cost ? $"Для ремонта нужно {cost} кр." : $"Восстановить броню за {cost} кр.";
        }

        private bool CanChangeGenerator(FlightSnapshot state, int type, int action)
        {
            if (!docked) return false;
            int fitted = type == 0 ? state.SpeedFitted : state.ShieldFitted;
            int owned = type == 0 ? state.SpeedOwned : state.ShieldOwned;
            int price = type == 0 ? config.speedGeneratorPrice : config.shieldGeneratorPrice;
            if (action == 0) return fitted > 0;
            if (state.SpeedFitted + state.ShieldFitted >= generatorSlots) return false;
            return action == 1 ? owned > fitted : owned < generatorSlots && state.Credits >= price;
        }

        private void RefreshGenerators(FlightSnapshot state)
        {
            string remove = docked ? "ЛКМ  ·  снять в запас" : "Установлен";
            int used = state.SpeedFitted + state.ShieldFitted;
            if (generatorTitle != null) generatorTitle.text = $"ГЕНЕРАТОРЫ   {used} / {generatorSlots}";
            if (modules.Length > 0) Paint(modules[0], state.Engine == ModuleState.Installed ? 0 : -1,
                state.Engine == ModuleState.Installed ? remove : "Свободный слот двигателя");
            if (modules.Length > 1) Paint(modules[1], state.Booster == ModuleState.Installed ? 1 : -1,
                state.Booster == ModuleState.Installed ? remove : "Свободный слот ускорителя");
            for (int i = 0; i < stock.Length; i++)
            {
                int n = i switch {
                    0 => state.Engine == ModuleState.Stored ? 1 : 0,
                    1 => state.Booster == ModuleState.Stored ? 1 : 0,
                    2 => state.SpeedOwned - state.SpeedFitted,
                    _ => state.ShieldOwned - state.ShieldFitted
                };
                bool fits = i < 2 ? i < modules.Length : used < generatorSlots;
                Paint(stock[i], n > 0 ? i : -1, n == 0 ? "Нет в запасе" :
                    !docked ? "Установка на верфи" : fits ? "ЛКМ  ·  установить" : "Нет свободного слота",
                    fits, $"×{n}");
            }
            for (int i = 0; i < generators.Length; i++)
            {
                int item = GeneratorItem(state, i);
                Paint(generators[i], item, item >= 0 ? remove : "Общий слот генераторов скорости и щита");
            }
            if (!Trading) return;
            PaintModuleOffer(0, state.Engine, config.enginePrice, state.Credits);
            PaintModuleOffer(1, state.Booster, config.boosterPrice, state.Credits);
            for (int type = 0; type < 2; type++)
            {
                int spare = type == 0 ? state.SpeedOwned - state.SpeedFitted : state.ShieldOwned - state.ShieldFitted;
                int action = spare > 0 ? 1 : 2;
                int price = type == 0 ? config.speedGeneratorPrice : config.shieldGeneratorPrice;
                string note = used >= generatorSlots ? "Все слоты заняты" :
                    spare > 0 ? $"ЛКМ  ·  установить со склада ({spare})" : $"ЛКМ  ·  купить и установить за {price} кр.";
                Paint(offers[type + 2], type + 2, note, CanChangeGenerator(state, type, action),
                    spare > 0 ? $"×{spare}" : price.ToString());
            }
        }

        private void PaintModuleOffer(int index, ModuleState module, int price, int balance)
        {
            if (index >= modules.Length) { Paint(offers[index], index, "Нет слота", false); return; }
            string note = module == ModuleState.Installed ? "Уже установлен" : module == ModuleState.Stored
                ? "ЛКМ  ·  установить со склада" : $"ЛКМ  ·  купить и установить за {price} кр.";
            Paint(offers[index], index, note, module == ModuleState.Stored || (module == ModuleState.Unowned && balance >= price),
                module == ModuleState.Unowned ? price.ToString() : module == ModuleState.Stored ? "×1" : "");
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
            if (!Trading && Hit(viewport, point))
            {
                int module = HitCell(modules, point);
                if (module == 0 && previous.Engine == ModuleState.Installed) RequestModule(true);
                if (module == 1 && previous.Booster == ModuleState.Installed) RequestModule(false);
                int generator = HitCell(generators, point);
                if (generator >= 0)
                {
                    int item = GeneratorItem(previous, generator);
                    if (item >= 0) GeneratorRequested?.Invoke(item == 3, -1);
                }
                return true;
            }
            if (!Trading)
            {
                int spare = HitCell(stock, point);
                if (spare < 0) return false;
                if (spare == 0 && modules.Length > 0 && previous.Engine == ModuleState.Stored) RequestModule(true);
                if (spare == 1 && modules.Length > 1 && previous.Booster == ModuleState.Stored) RequestModule(false);
                if (spare >= 2 && CanChangeGenerator(previous, spare - 2, 1))
                    GeneratorRequested?.Invoke(spare == 3, 1);
                return true;
            }
            int index = HitCell(offers, point);
            if (index < 0) return false;
            if (index < 2)
            {
                var state = index == 0 ? previous.Engine : previous.Booster;
                if (index < modules.Length && state != ModuleState.Installed) RequestModule(index == 0);
                return true;
            }
            int type = index - 2;
            int action = CanChangeGenerator(previous, type, 1) ? 1 : 2;
            if (CanChangeGenerator(previous, type, action))
                GeneratorRequested?.Invoke(type == 1, action);
            return true;
        }

        private void UpdateTooltip(Vector2 point)
        {
            string tip = null;
            if (source < 0 && !rotating)
            {
                if (!Trading && Hit(viewport, point))
                {
                    foreach (var cell in slots)
                        if (Hit(cell.Rect, point)) { tip = cell.Tip; break; }
                }
                else
                {
                    var items = Trading ? offers : stock;
                    int index = HitCell(items, point);
                    if (index >= 0) tip = items[index].Tip;
                    else if (!Trading && (index = CellAt(point)) >= 0 && displayed[index] > 0)
                        tip = "Лом";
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

        private void RequestModule(bool engine)
        {
            var module = engine ? previous.Engine : previous.Booster;
            if (module == ModuleState.Unowned && !Trading) return;
            if (module == ModuleState.Unowned && previous.Credits < (engine ? config.enginePrice : config.boosterPrice))
                return;
            YardAction action = module switch
            {
                ModuleState.Installed => engine ? YardAction.RemoveEngine : YardAction.RemoveBooster,
                ModuleState.Stored => engine ? YardAction.FitEngine : YardAction.FitBooster,
                _ => engine ? YardAction.BuyEngine : YardAction.BuyBooster
            };
            ServiceRequested?.Invoke(action);
        }

        private TMP_Text StoreRow(int y, int width, int dx, Color color)
        {
            var row = Box(store, 14 + dx, y, width, 40, color);
            var text = Label(0, 0, width, 40, "", 16, Color.white);
            text.rectTransform.SetParent(row, false);
            text.alignment = TextAlignmentOptions.Center;
            return text;
        }

        public void SetDocked(bool active)
        {
            docked = active;
            tooltipFrame.gameObject.SetActive(false);
            previous.Credits = -1;
        }

        private void UpdateStore(FlightSnapshot state)
        {
            tradeWallet.text = $"Баланс   {state.Credits:N0} кр.";
            manifest.text = $"Лом   ×{state.Scrap}     /     {config.scrapPrice} кр. за ед.\n\nТрюм   {state.Scrap} / {config.Capacity}";
            int price = config.PurchasePrice;
            status.text = state.Scrap >= config.Capacity ? "АСТЕР   /   Трюм полон"
                : state.Credits < price ? "АСТЕР   /   Мало кредитов" : "АСТЕР   /   Рынок лома";
            status.color = Cyan;
            sell.text = $"Продать весь лом ({state.Scrap})   +{state.Scrap * config.scrapPrice} кр.";
            sell.color = state.Scrap > 0 ? Color.white : Muted;
            buyOne.text = $"Купить 1   {price} кр.";
            buyFive.text = $"Купить 5   {price * 5} кр.";
            canBuyOne = state.Credits >= price && state.Scrap < config.Capacity;
            buyOne.color = canBuyOne ? Cyan : Color.gray;
            canBuyFive = state.Credits >= price * 5 && state.Scrap + 5 <= config.Capacity;
            buyFive.color = canBuyFive ? Cyan : Color.gray;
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
                if (docked && TryEquipmentClick(point)) return;
                if (Trading)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(repair.rectTransform, point) &&
                        previous.ShipArmor < hull.armor && previous.Credits >= (hull.armor - previous.ShipArmor) * config.repairPerPoint)
                        ServiceRequested?.Invoke(YardAction.Repair);
                    bool Clicked(TMP_Text button) => RectTransformUtility.RectangleContainsScreenPoint(button.rectTransform, point);
                    if (Clicked(sell) && previous.Scrap > 0) SellRequested?.Invoke();
                    else if (Clicked(buyOne) && canBuyOne) BuyRequested?.Invoke(1);
                    else if (Clicked(buyFive) && canBuyFive) BuyRequested?.Invoke(5);
                    else if (Clicked(depart)) DepartRequested?.Invoke();
                    return;
                }
                rotating = RectTransformUtility.RectangleContainsScreenPoint(preview, point);
                int cell = CellAt(point);
                if (cell >= 0 && displayed[cell] > 0)
                {
                    source = cell;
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

        public void Show(FlightSnapshot state, bool trade)
        {
            Hide();
            trade = trade && docked;
            inventory.gameObject.SetActive(!trade);
            store.gameObject.SetActive(trade);
            root.SetActive(true);
            camera.enabled = !trade;
            previous.Credits = previous.Scrap = previous.ShipArmor = -1;
            Refresh(state);
        }

        public void Refresh(FlightSnapshot state)
        {
            if (previous.Credits != state.Credits || previous.ShipArmor != state.ShipArmor ||
                previous.Engine != state.Engine || previous.Booster != state.Booster ||
                previous.SpeedFitted != state.SpeedFitted || previous.ShieldFitted != state.ShieldFitted ||
                previous.SpeedOwned != state.SpeedOwned || previous.ShieldOwned != state.ShieldOwned)
                RefreshYard(state);
            if (Trading && (previous.Credits != state.Credits || previous.Scrap != state.Scrap))
                UpdateStore(state);
            if (!Trading && (previous.Credits != state.Credits || previous.Gold != state.Gold))
                wallet.text = $"<color=#56E4DF>Кредиты</color>  {state.Credits:N0}\n<color=#FFCE71>Золото</color>  {state.Gold:N0}";
            if (previous.ShipArmor != state.ShipArmor || previous.ShipShield != state.ShipShield || previous.MaxShipShield != state.MaxShipShield)
                defense.text = $"Щит: {state.ShipShield} / {state.MaxShipShield}\nБроня: {state.ShipArmor} / {hull.armor}";
            if (!Trading && previous.Scrap != state.Scrap)
            {
                bool full = state.Scrap >= config.Capacity;
                capacity.text = (full ? "<color=#FFCE71>ЗАПОЛНЕНО    </color>" : "") + $"Грузовой отсек    {state.Scrap} / {config.Capacity}";
                fill.localScale = new Vector3((float)state.Scrap / Mathf.Max(1, config.Capacity), 1, 1);
            }
            previous = state;
            if (!Trading) RefreshCargo(state);
        }

        private void RefreshCargo(FlightSnapshot state)
        {
            for (int i = 0; i < stacks.Length; i++)
            {
                byte n = state.CargoSlots?[i] ?? 0;
                if (displayed[i] == n) continue;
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
