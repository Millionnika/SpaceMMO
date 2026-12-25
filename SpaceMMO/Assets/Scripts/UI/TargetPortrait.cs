using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class TargetPortrait
    {
        private static Sprite disc, ring, fallback;
        private readonly Image frame;
        private readonly Image picture;
        private readonly TMP_Text title, distance;
        private readonly Image shield, armor;

        private static Sprite Load(string key)
        {
            var texture = Resources.Load<Texture2D>(key);
            return Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }

        public TargetPortrait(Image root, TMP_FontAsset font, TMP_Text assigned, bool showDefense = false)
        {
            if (!disc)
            {
                disc = Load("TargetDisc");
                ring = Load("TargetRing");
                fallback = Load("TargetFallback");
            }
            foreach (Transform child in root.transform) child.gameObject.SetActive(false);
            root.color = Color.clear;
            root.rectTransform.sizeDelta = new Vector2(108,105);
            root.rectTransform.localScale = Vector3.one;
            root.rectTransform.pivot = Vector2.one*.5f;
            frame = Layer(root.transform,disc,76,Color.black);
            frame.rectTransform.anchoredPosition = new Vector2(0,18);
            Layer(frame.transform,disc,73,new Color32(9,20,30,248));
            showDefense |= assigned != null;
            if (showDefense)
            {
                shield = Gauge(70,new Color32(67,214,255,255));
                armor = Gauge(61,new Color32(255,161,67,255));
            }
            var mask = Layer(frame.transform,disc,showDefense ? 49 : 68,Color.white);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            picture = Layer(mask.transform,fallback,showDefense ? 49 : 68,Color.white);
            var plate = new GameObject("Caption Bg", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.transform.SetParent(root.transform, false);
            plate.rectTransform.anchoredPosition = new Vector2(0, -40);
            plate.rectTransform.sizeDelta = new Vector2(106, 34);
            plate.color = new Color(.025f, .06f, .10f, .86f);
            plate.raycastTarget = false;
            title = Label(root.transform,font,-31,12);
            title.enableAutoSizing = true;
            title.fontSizeMax = 12f;
            title.fontSizeMin = 8.5f;
            distance = Label(root.transform,font,-46,11);
            if (assigned)
            {
                assigned.transform.SetParent(root.transform,false);
                assigned.gameObject.SetActive(true);
                Position(assigned,-63,11);
            }
        }

        private static Image Layer(Transform parent,Sprite sprite,int size,Color color)
        {
            var image = new GameObject("Portrait",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent,false);
            image.rectTransform.sizeDelta = Vector2.one*size;
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Image Gauge(int size,Color color)
        {
            Image Arc(Color tint)
            {
                var image = Layer(frame.transform,ring,size,tint);
                image.type = Image.Type.Filled;
                image.fillMethod = Image.FillMethod.Radial360;
                image.fillOrigin = (int)Image.Origin360.Bottom;
                image.rectTransform.localRotation = Quaternion.Euler(0,0,-45);
                image.fillAmount = .75f;
                return image;
            }
            Arc(new Color32(109,45,51,255));
            return Arc(color);
        }

        private static TMP_Text Label(Transform parent,TMP_FontAsset font,int y,int size)
        {
            var label = new GameObject("Caption",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent,false);
            label.font = font;
            Position(label,y,size);
            return label;
        }

        private static void Position(TMP_Text label,int y,int size)
        {
            var r = label.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.one*.5f;
            r.anchoredPosition = new Vector2(0,y);
            r.sizeDelta = new Vector2(110,16);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        public void Set(string name,Sprite icon)
        {
            title.text = name;
            picture.sprite = icon ? icon : fallback;
        }

        public void Draw(float km,bool selected,float shields,float hp)
        {
            frame.color = selected ? new Color32(103,244,218,255) : new Color32(58,79,98,255);
            title.color = selected ? frame.color : Color.white;
            SpaceUnits.SetDistance(distance, km);
            if (!shield) return;
            shield.fillAmount = .75f*Mathf.Clamp01(shields);
            armor.fillAmount = .75f*Mathf.Clamp01(hp);
        }
    }
}
