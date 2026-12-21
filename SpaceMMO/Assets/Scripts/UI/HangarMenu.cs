using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class HangarMenu : System.IDisposable
    {
        private readonly HullDefinition[] owned;
        private readonly Transform fallback;
        private readonly RectTransform root, prev, next, enter, back;
        private readonly Image prevBg, nextBg, enterBg, backBg;
        private readonly Image[] prevBorder, nextBorder, enterBorder, backBorder;
        private readonly TMP_Text prevText, nextText, enterText, backText;
        private float prevHover, nextHover, enterHover, backHover;
        public bool BackPressed { get; private set; }
        private readonly TMP_Text title, type, stats, number;
        private readonly Camera camera;
        private readonly RenderTexture texture;
        private Transform model;
        private int index;

        public HangarMenu(Transform parent, TMP_FontAsset font, HullDefinition[] owned, Transform fallback, int initialIndex = 0)
        {
            this.owned = owned;
            this.fallback = fallback;
            var old = parent.Find("Hangar")?.gameObject;
            if (old != null) Object.Destroy(old);
            var go = new GameObject("Hangar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
            root = go.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.GetComponent<Image>().color = new Color32(4, 11, 20, 255);

            var frame = EveUi.Rect(root, "Hangar Frame", Vector2.zero, new Vector2(920, 500));
            frame.gameObject.AddComponent<Image>().color = EveUi.PanelBg;
            EveUi.AddBorder(frame, EveUi.BorderIdle, 1.5f);

            EveUi.Box(frame, "Header", new Vector2(0, 218), new Vector2(920, 64), EveUi.HeaderBg);
            EveUi.Text(frame, font, "КОСМИЧЕСКИЙ РУБЕЖ   /   АНГАР", new Vector2(0, 228), new Vector2(640, 32), 23, Color.white);
            EveUi.Text(frame, font, "Выберите корпус для вылета в сектор", new Vector2(0, 202), new Vector2(540, 22), 13, EveUi.Muted);

            var viewPanel = EveUi.Box(frame, "Viewport", new Vector2(-195, -24), new Vector2(490, 384), EveUi.SubPanelBg).rectTransform;
            EveUi.AddBorder(viewPanel, EveUi.BorderIdle, 1f);
            EveUi.Box(viewPanel, "View Header", new Vector2(0, 178), new Vector2(490, 28), EveUi.SubHeaderBg);
            EveUi.Text(viewPanel, font, "ПРЕВЬЮ КОРПУСА", new Vector2(12, 178), new Vector2(460, 24), 13, Color.white, TextAlignmentOptions.Left);

            var display = EveUi.Rect(viewPanel, "Render", new Vector2(0, -14), new Vector2(466, 336));
            texture = new RenderTexture(768, 564, 24);
            display.gameObject.AddComponent<RawImage>().texture = texture;
            camera = new GameObject("Hangar camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, -1500, 0);
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = EveUi.SubPanelBg;
            camera.farClipPlane = 100;
            camera.targetTexture = texture;

            var infoPanel = EveUi.Box(frame, "Specs", new Vector2(246, -24), new Vector2(380, 384), EveUi.SubPanelBg).rectTransform;
            EveUi.AddBorder(infoPanel, EveUi.BorderIdle, 1f);
            EveUi.Box(infoPanel, "Specs Header", new Vector2(0, 178), new Vector2(380, 28), EveUi.SubHeaderBg);
            EveUi.Text(infoPanel, font, "АКТИВНЫЙ КОРПУС", new Vector2(12, 178), new Vector2(350, 24), 13, Color.white, TextAlignmentOptions.Left);

            title = EveUi.Text(infoPanel, font, "", new Vector2(0, 126), new Vector2(340, 42), 30, Color.white);
            type = EveUi.Text(infoPanel, font, "", new Vector2(0, 90), new Vector2(340, 24), 15, EveUi.Accent);
            stats = EveUi.Text(infoPanel, font, "", new Vector2(0, -12), new Vector2(310, 160), 17, new Color(.86f, .93f, .98f), TextAlignmentOptions.TopLeft);
            number = EveUi.Text(infoPanel, font, "", new Vector2(0, -110), new Vector2(300, 24), 13, EveUi.Muted);

            (prev, prevBg, prevBorder, prevText) = CreateButton(infoPanel, font, new Vector2(-94, -154), new Vector2(166, 44), "←  НАЗАД");
            (next, nextBg, nextBorder, nextText) = CreateButton(infoPanel, font, new Vector2(94, -154), new Vector2(166, 44), "ДАЛЕЕ  →");
            (enter, enterBg, enterBorder, enterText) = CreateButton(frame, font, new Vector2(96, -282), new Vector2(280, 48), "НА БОРТ   [Enter]");
            (back, backBg, backBorder, backText) = CreateButton(frame, font, new Vector2(-176, -282), new Vector2(210, 48), "В МЕНЮ   [Esc]");

            Select(initialIndex);
        }

        private static (RectTransform, Image, Image[], TMP_Text) CreateButton(Transform parent, TMP_FontAsset font, Vector2 pos, Vector2 size, string text)
        {
            var r = EveUi.Rect(parent, text, pos, size);
            var bg = r.gameObject.AddComponent<Image>();
            bg.color = EveUi.ButtonIdle;
            var borders = EveUi.AddBorder(r, EveUi.BorderIdle, 1.3f);
            var label = EveUi.Text(r, font, text, Vector2.zero, size - new Vector2(14, 6), 15, Color.white);
            return (r, bg, borders, label);
        }

        private void Select(int value)
        {
            index = (value + owned.Length) % owned.Length;
            var h = owned[index];
            title.text = h.displayName;
            type.text = h.shipClass;
            number.text = $"Корабль {index + 1} из {owned.Length}";
            string weap = h.startingWeapons != null && h.startingWeapons.Length > 0 && h.startingWeapons[0] != null && h.startingWeapons[0].weapon != null && h.startingWeapons[0].weapon.kind == WeaponKind.Missile
                ? "Ракетные залпы" : "Рельсотроны";
            stats.text = $"Броня / Щит<pos=210>{h.armor} / {h.shield}\nСкорость<pos=210>{h.maxSpeed} км/с\nВооружение<pos=210>{weap}\nОрудийные слоты<pos=210>{h.weaponSlots}\nТрюм<pos=210>{h.cargoCapacity}";
            prev.gameObject.SetActive(owned.Length > 1);
            next.gameObject.SetActive(owned.Length > 1);
            if (model != null) Object.Destroy(model.gameObject);
            model = ContactPreview.CopyModel(h.hullModel != null ? h.hullModel.transform : fallback, camera);
            model.localPosition = Vector3.forward * 40;
            model.localRotation = Quaternion.Euler(32, 55, 0);
            var bounds = new Bounds(model.position, Vector3.zero);
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(mesh.bounds);
            model.position += model.position - bounds.center;
            camera.orthographicSize = Mathf.Max(.1f, bounds.extents.magnitude * 1.08f);
        }

        public HullDefinition Tick()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 pointer = mouse?.position.ReadValue() ?? Vector2.negativeInfinity;
            bool pressed = mouse?.leftButton.isPressed == true;
            bool clicked = mouse?.leftButton.wasPressedThisFrame == true;

            bool StepBtn(RectTransform btn, Image bg, Image[] borders, TMP_Text label, ref float hoverT)
            {
                if (!btn.gameObject.activeSelf) return false;
                bool hover = RectTransformUtility.RectangleContainsScreenPoint(btn, pointer);
                EveUi.AnimateButton(btn, bg, borders, label, hover, pressed, true, false, ref hoverT);
                return clicked && hover;
            }

            if (StepBtn(prev, prevBg, prevBorder, prevText, ref prevHover) || kb?.leftArrowKey.wasPressedThisFrame == true) Select(index - 1);
            if (StepBtn(next, nextBg, nextBorder, nextText, ref nextHover) || kb?.rightArrowKey.wasPressedThisFrame == true) Select(index + 1);
            model.Rotate(Vector3.up, Time.unscaledDeltaTime * 8);
            BackPressed = StepBtn(back, backBg, backBorder, backText, ref backHover) || kb?.escapeKey.wasPressedThisFrame == true;
            return StepBtn(enter, enterBg, enterBorder, enterText, ref enterHover) || kb?.enterKey.wasPressedThisFrame == true ? owned[index] : null;
        }

        public void Dispose()
        {
            if (camera)
            {
                camera.targetTexture = null;
                Object.Destroy(camera.gameObject);
            }
            Object.Destroy(texture);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
