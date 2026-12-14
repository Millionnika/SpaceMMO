using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class CargoPanel
    {
        private readonly CargoConfig config;
        private readonly GameObject root;
        private readonly RectTransform panel, close, fill;
        private readonly TMP_Text wallet, defense, capacity;
        private readonly TMP_Text[] counts;
        private readonly GameObject[] stacks;
        private readonly DefenseConfig hull;
        private FlightSnapshot previous;
        private static readonly Color Ink = new Color32(9, 20, 33, 255);
        private static readonly Color Tile = new Color32(22, 43, 61, 255);
        private static readonly Color Cyan = new Color32(86, 228, 223, 255);
        private static readonly Color Muted = new Color32(157, 189, 209, 255);
        public bool Open => root.activeSelf;

        private readonly TMP_FontAsset font;
        private readonly RectTransform[] weapons;
        private readonly string[] details;
        private readonly TMP_Text tooltip, performance, equipment, engineAction, boosterAction, repair;
        private readonly float baseSpeed, baseAcceleration, turnRate;
        private readonly int weaponCount;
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
        private int hovered = -1;
        public event System.Action<int, int> MoveRequested;
        private readonly byte[] displayed = new byte[CargoConfig.MaxSlots];
        private readonly RectTransform[] cells;
        private readonly RectTransform ghost, highlight;
        private readonly TMP_Text ghostCount;
        private int source = -1;
        private bool rotating;
        private static readonly Color Edge = new Color32(42, 116, 144, 255);
        private static readonly Color Slot = new Color32(27, 79, 112, 255);

        public CargoPanel(Transform parent, CargoConfig config, DefenseConfig hull, RailgunConfig[] guns,
            Transform ship, Texture icon, TMP_FontAsset font, float speed, float acceleration, float turn)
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
            panel = Box(root.transform, 0, 0, 1120, 646, new Color32(6, 10, 20, 239));
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            Box(panel, 0, 0, 1120, 4, Edge);
            Center(300, 10, 520, 44, "МЕНЮ СНАРЯЖЕНИЯ", 26, Color.white);
            close = Frame(970, 15, 128, 34);
            Center(970, 15, 128, 34, "Закрыть", 16, Color.white);
            Frame(20, 70, 212, 144);
            preview = Rect(panel, 26, 76, 200, 101);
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
            Center(20, 177, 212, 30, "Корабль экипажа", 17, Color.white);
            Frame(20, 226, 212, 366);
            Center(20, 234, 212, 32, "ХАРАКТЕРИСТИКИ", 17, Color.white);
            baseSpeed = speed;
            baseAcceleration = acceleration;
            turnRate = turn;
            weaponCount = guns.Length;
            performance = Label(34, 275, 190, 84, "", 16, Muted);
            defense = Label(34, 363, 190, 60, "", 17, Cyan);
            equipment = Label(34, 423, 190, 55, "", 16, Muted);
            Box(panel, 34, 493, 184, 1, Edge);
            wallet = Label(34, 502, 190, 76, "", 17, Color.white);
            Frame(244, 70, 332, 144);
            Center(244, 73, 332, 31, "ОРУЖИЕ", 17, Color.white);
            Frame(244, 226, 332, 144);
            Center(244, 229, 332, 31, "МОДУЛИ", 17, Color.white);
            engineAction = ModuleRow(261, "Двигатель", $"+{config.speedBonus:0.#} м/с");
            boosterAction = ModuleRow(313, "Ускоритель", $"+{config.accelerationBonus:0.#} м/с²");
            weapons = new RectTransform[guns.Length];
            details = new string[guns.Length];
            for (int i = 0; i < 12; i++)
            {
                int x = 256 + i % 6 * 52, y = 105 + i / 6 * 52;
                var tile = Box(panel, x, y, 48, 48, Slot);
                if (i >= guns.Length)
                {
                    Center(x, y, 48, 48, "•", 26, Edge);
                    continue;
                }
                weapons[i] = tile;
                Rect(tile, 1, 1, 46, 46).gameObject.AddComponent<RawImage>().texture = icon;
                var gun = guns[i];
                details[i] = $"<color=#56E4DF>Рельсотрон М   /   {i+1:00}</color>\n\nУрон: {gun.damage}\nДальность: {gun.range:0.##} м\nПерезарядка: {gun.reload:0.##} с";
            }
            Frame(244, 382, 332, 210);
            tooltip = Label(264, 392, 292, 190, Hint, 19, Muted);
            store = Box(panel, 246, 384, 328, 206, Ink);
            status = StoreRow(3, 300, 0, Ink);
            sell = StoreRow(44, 300, 0, Slot);
            buyOne = StoreRow(96, 146, 0, Tile);
            buyFive = StoreRow(96, 146, 154, Tile);
            depart = StoreRow(148, 300, 0, Tile);
            depart.text = "Отстыковаться   [B]";
            SetStore(false);
            Frame(588, 70, 510, 522);
            Center(588, 73, 510, 31, "ИНВЕНТАРЬ", 17, Color.white);
            capacity = Label(605, 473, 476, 32, "", 18, Color.white);
            Box(panel, 605, 514, 476, 6, Tile);
            fill = Box(panel, 605, 514, 476, 6, Cyan);
            cells = new RectTransform[config.slots];
            counts = new TMP_Text[config.slots];
            stacks = new GameObject[config.slots];
            for (int i = 0; i < 45; i++)
            {
                int x = 602 + i % 9 * 54, y = 105 + i / 9 * 54;
                if (i >= config.slots)
                {
                    Box(panel, x, y, 50, 50, Tile);
                    Center(x, y, 50, 50, "?", 18, Edge);
                    continue;
                }
                var cell = Box(panel, x, y, 50, 50, Slot);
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
                counts[i] = Label(x + 27, y + 29, 23, 19, "", 14, Cyan);
            }
            highlight = Box(panel, 0, 0, 50, 50, new Color(.3f, 1f, .9f, .35f));
            ghost = Object.Instantiate(stacks[0], panel).GetComponent<RectTransform>();
            ghostCount = Object.Instantiate(counts[0], ghost);
            ghostCount.rectTransform.anchoredPosition = new Vector2(26, -29);
            Box(panel, 604, 403, 478, 45, Tile);
            repair = Label(604, 403, 478, 45, "", 17, Cyan);
            repair.alignment = TextAlignmentOptions.Center;
            Label(605, 532, 477, 42, $"Лом: до {config.scrapPerSlot} ед. в ячейке     /     ?   Недоступно", 15, Muted);
            Center(20, 598, 1080, 42, "ЛКМ — переместить груз или вращать корабль      /      Смена снаряжения только на верфи      /      I или Esc — закрыть", 16, Muted);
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

        private TMP_Text ModuleRow(int y, string name, string bonus)
        {
            Box(panel, 256, y, 48, 46, Slot);
            Center(256, y, 48, 46, name.Substring(0, 1), 22, Cyan);
            Label(312, y, 115, 46, $"{name}\n<color=#56E4DF>{bonus}</color>", 14, Color.white);
            Box(panel, 430, y, 134, 46, Tile);
            var button = Label(430, y, 134, 46, "", 14, Cyan);
            button.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private void ModuleButton(TMP_Text button, ModuleState module, int price, int balance)
        {
            bool dock = store.gameObject.activeSelf;
            button.color = module == ModuleState.Unowned && balance < price ? Muted : Cyan;
            button.text = module switch
            {
                ModuleState.Installed => dock ? "Снять" : "Установлен",
                ModuleState.Stored => dock ? "Установить" : "На складе",
                _ when !dock => "На верфи",
                _ when balance < price => $"Нужно {price} кр.",
                _ => $"Купить + монтаж\n{price} кр."
            };
        }

        private void RefreshYard(FlightSnapshot state)
        {
            bool engine = state.Engine == ModuleState.Installed;
            bool booster = state.Booster == ModuleState.Installed;
            float speed = baseSpeed + (engine ? config.speedBonus : 0f);
            float acceleration = baseAcceleration + (booster ? config.accelerationBonus : 0f);
            performance.text = $"Скорость: {speed:0.#} м/с\nУскорение: {acceleration:0.#} м/с²\nПоворот: {turnRate:0.#}°/с";
            equipment.text = $"Оружие: {weaponCount}\nМодули: {(engine ? 1 : 0) + (booster ? 1 : 0)} / 2";
            ModuleButton(engineAction, state.Engine, config.enginePrice, state.Credits);
            ModuleButton(boosterAction, state.Booster, config.boosterPrice, state.Credits);
            int cost = (hull.armor - state.ShipArmor) * config.repairPerPoint;
            repair.color = cost > 0 && state.Credits >= cost ? Cyan : Muted;
            repair.text = !store.gameObject.activeSelf ? "Обслуживание доступно пилоту на верфи" :
                cost == 0 ? "Броня полностью восстановлена" :
                state.Credits < cost ? $"Для ремонта нужно {cost} кр." : $"Восстановить броню за {cost} кр.";
        }

        private void RequestModule(bool engine)
        {
            var module = engine ? previous.Engine : previous.Booster;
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

        public void SetStore(bool active)
        {
            store.gameObject.SetActive(active);
            tooltip.gameObject.SetActive(!active);
            previous.Credits = -1;
        }

        private void UpdateStore(FlightSnapshot state)
        {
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

        private const string Hint = "Наведите курсор на оружие, чтобы увидеть характеристики.";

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
            if (pressed)
            {
                if (store.gameObject.activeSelf)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(engineAction.rectTransform, point)) RequestModule(true);
                    else if (RectTransformUtility.RectangleContainsScreenPoint(boosterAction.rectTransform, point)) RequestModule(false);
                    else if (RectTransformUtility.RectangleContainsScreenPoint(repair.rectTransform, point) &&
                        previous.ShipArmor < hull.armor && previous.Credits >= (hull.armor - previous.ShipArmor) * config.repairPerPoint)
                        ServiceRequested?.Invoke(YardAction.Repair);
                }
                if (store.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(store, point))
                {
                    bool Hit(TMP_Text button) => RectTransformUtility.RectangleContainsScreenPoint(button.rectTransform, point);
                    if (Hit(sell) && previous.Scrap > 0) SellRequested?.Invoke();
                    else if (Hit(buyOne) && canBuyOne) BuyRequested?.Invoke(1);
                    else if (Hit(buyFive) && canBuyFive) BuyRequested?.Invoke(5);
                    else if (Hit(depart)) DepartRequested?.Invoke();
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
            int next = -1;
            for (int i = 0; i < weapons.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(weapons[i], point))
                    next = i;
            if (next == hovered) return;
            hovered = next;
            tooltip.text = next < 0 ? Hint : details[next];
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
            root.SetActive(true);
            camera.enabled = true;
            previous.Credits = previous.Scrap = previous.ShipArmor = -1;
            Refresh(state);
        }

        public void Refresh(FlightSnapshot state)
        {
            if (previous.Credits != state.Credits || previous.ShipArmor != state.ShipArmor ||
                previous.Engine != state.Engine || previous.Booster != state.Booster)
                RefreshYard(state);
            if (store.gameObject.activeSelf && (previous.Credits != state.Credits || previous.Scrap != state.Scrap))
                UpdateStore(state);
            if (previous.Credits != state.Credits || previous.Gold != state.Gold)
                wallet.text = $"<color=#56E4DF>Кредиты</color>  {state.Credits:N0}\n<color=#FFCE71>Золото</color>  {state.Gold:N0}";
            if (previous.ShipArmor != state.ShipArmor || previous.ShipShield != state.ShipShield)
                defense.text = $"Щит: {state.ShipShield} / {hull.shield}\nБроня: {state.ShipArmor} / {hull.armor}";
            if (previous.Scrap != state.Scrap)
            {
                bool full = state.Scrap >= config.Capacity;
                capacity.text = (full ? "<color=#FFCE71>ЗАПОЛНЕНО    </color>" : "") + $"Грузовой отсек    {state.Scrap} / {config.Capacity}";
                fill.localScale = new Vector3((float)state.Scrap / config.Capacity, 1, 1);
            }
            for (int i = 0; i < stacks.Length; i++)
            {
                byte n = state.CargoSlots?[i] ?? 0;
                if (displayed[i] == n) continue;
                if (source == i) CancelDrag();
                displayed[i] = n;
                stacks[i].SetActive(n > 0);
                counts[i].text = n > 0 ? $"x{n}" : "";
            }
            previous = state;
        }

        public bool CloseHit(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(close, point);
        public void Hide()
        {
            CancelDrag();
            rotating = false;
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
