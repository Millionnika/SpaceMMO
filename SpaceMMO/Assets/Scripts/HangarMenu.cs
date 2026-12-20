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
        private readonly TMP_FontAsset font;
        private readonly RectTransform root, prev, next, enter;
        private readonly TMP_Text title, type, stats, number;
        private readonly Camera camera;
        private readonly RenderTexture texture;
        private Transform model;
        private int index;
        private static readonly Color Accent = new Color32(86, 228, 223, 255);
        private static readonly Color Panel = new Color32(14, 33, 49, 255);

        public HangarMenu(Transform parent, TMP_FontAsset font, HullDefinition[] owned, Transform fallback)
        {
            this.font = font;
            this.owned = owned;
            this.fallback = fallback;
            var go = new GameObject("Hangar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
            root = go.GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.GetComponent<Image>().color = new Color32(4,12,22,255);
            Label(root,"АНГАР    /    МОИ КОРАБЛИ",0,247,23,Accent);
            var panel = Box(root,0,20,844,368,Panel);
            Box(panel,0,183,844,2,Accent);
            var display = Box(panel,-178,0,452,332,Color.clear);
            texture = new RenderTexture(768,564,24);
            display.gameObject.AddComponent<RawImage>().texture = texture;
            camera = new GameObject("Hangar camera",typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0,-1500,0);
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Panel;
            camera.farClipPlane = 100;
            camera.targetTexture = texture;
            Box(panel,56,0,1,274,new Color32(43,76,96,255));
            title = Label(panel,"",235,112,34,Color.white);
            type = Label(panel,"",235,70,19,Accent);
            stats = Label(panel,"",235,-43,19,Color.white);
            stats.alignment = TextAlignmentOptions.Left;
            stats.rectTransform.sizeDelta = new Vector2(264,158);
            prev = Button(-344,156,"Назад");
            next = Button(344,156,"Далее");
            enter = Button(0,304,"На борт    [Enter]");
            number = Label(root,"",0,-285,16,Accent);
            Select(0);
        }

        private RectTransform Button(float x,float width,string text)
        {
            var button = Box(root,x,-221,width,54,Panel);
            Label(button,text,0,0,19,Color.white);
            return button;
        }

        private static RectTransform Box(Transform parent,float x,float y,float w,float h,Color color)
        {
            var rect = new GameObject("Panel",typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(w,h);
            if (color.a > 0) rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        private TMP_Text Label(RectTransform parent,string text,float x,float y,int size,Color color)
        {
            var rect = Box(parent,x,y,Mathf.Min(336,parent.sizeDelta.x > 0 ? parent.sizeDelta.x : 336),54,Color.clear);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = 12;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.text = text;
            return label;
        }

        private void Select(int value)
        {
            index = (value + owned.Length) % owned.Length;
            var h = owned[index];
            title.text = h.displayName;
            type.text = h.shipClass;
            number.text = $"Корабль {index+1} из {owned.Length}";
            stats.text = $"Броня<pos=185>{h.armor}\nСкорость<pos=185>{h.maxSpeed} км/с\nОрудийные слоты<pos=185>{h.weaponSlots}\nГенераторы<pos=185>{h.generalSlots}\nТрюм<pos=185>{h.cargoCapacity}";
            prev.gameObject.SetActive(owned.Length > 1);
            next.gameObject.SetActive(owned.Length > 1);
            if (model != null) Object.Destroy(model.gameObject);
            model = ContactPreview.CopyModel(h.hullModel != null ? h.hullModel.transform : fallback,camera);
            model.localPosition = Vector3.forward * 40;
            model.localRotation = Quaternion.Euler(32,55,0);
            var bounds = new Bounds(model.position,Vector3.zero);
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(mesh.bounds);
            model.position += model.position - bounds.center;
            camera.orthographicSize = Mathf.Max(.1f, bounds.extents.magnitude * 1.08f);
        }

        public HullDefinition Tick()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool Click(RectTransform button)
            {
                if (!button.gameObject.activeSelf || mouse == null) return false;
                bool hover = RectTransformUtility.RectangleContainsScreenPoint(button,mouse.position.ReadValue());
                button.GetComponent<Image>().color = hover ? new Color32(15,129,143,255) :
                    button == enter ? new Color32(13,93,113,255) : Panel;
                return hover && mouse.leftButton.wasPressedThisFrame;
            }
            if (Click(prev) || kb?.leftArrowKey.wasPressedThisFrame == true) Select(index-1);
            if (Click(next) || kb?.rightArrowKey.wasPressedThisFrame == true) Select(index+1);
            model.Rotate(Vector3.up,Time.unscaledDeltaTime*8);
            return Click(enter) || kb?.enterKey.wasPressedThisFrame == true ? owned[index] : null;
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
