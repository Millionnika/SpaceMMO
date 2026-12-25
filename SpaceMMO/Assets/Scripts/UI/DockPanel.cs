using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    internal sealed class DockPanel
    {
        private enum Page { Dock, Market, Ships, Missions }
        private const int Rows = 7;
        private static readonly Color Ink = new Color32(7,17,29,255), Panel = new Color32(14,32,49,255),
            Tile = new Color32(22,49,70,255), Active = new Color32(20,93,105,255),
            Teal = new Color32(99,236,215,255), Dim = new Color32(158,187,209,255), Gold = new Color32(255,201,114,255);
        private readonly Goods goods;
        private readonly SectorDefinition sector;
        private readonly PrototypeNetwork network;
        private readonly TMP_FontAsset font;
        private readonly RectTransform root, panel, prompt, shade;
        private readonly List<Row> buttons = new();
        private readonly List<TMP_Text> labels = new();
        private readonly List<RectTransform> boxes = new();
        private int buttonCount, labelCount, boxCount, left, right, selected = -1, revision = -1, armor;
        private bool sale, dirty = true;
        private Page page;
        private string notice = "";
        private sealed class Row
        {
            public Image Image;
            public TMP_Text Text;
            public int Key;
            public Color Base;
            public bool Enabled;
        }

        public DockPanel(Transform parent, TMP_FontAsset font, Goods goods, PrototypeNetwork network, SectorDefinition sector)
        {
            this.font = font;
            this.sector = sector;
            this.goods = goods;
            this.network = network;
            root = Rect(parent, "Aster", 0,0,1280,720);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 490;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            prompt = Rect(root, "Dock hint", 0, 0, 380, 34);
            prompt.anchorMin = prompt.anchorMax = new Vector2(.5f, 0f);
            prompt.anchoredPosition = new Vector2(0, 128);
            prompt.gameObject.AddComponent<Image>().color = EveUi.PanelBg;
            EveUi.AddBorder(prompt, EveUi.BorderHover, 1.4f);
            var hint = Text(prompt);
            hint.text = "Нажмите  <color=#63ECD7>[B]</color>, чтобы войти в док";
            hint.alignment = TextAlignmentOptions.Center;
            hint.fontSize = 17;
            shade = Rect(root,"Dim background",0,0,0,0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.gameObject.AddComponent<Image>().color = new Color32(2,8,18,211);
            panel = Rect(root,"Station",0,0,1100,610);
            panel.gameObject.AddComponent<Image>().color = Ink;
            EveUi.AddBorder(panel, EveUi.BorderIdle, 1.5f);
            prompt.gameObject.SetActive(false);
            shade.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            Place(r,x,y,w,h);
            return r;
        }

        private static void Place(RectTransform r, float x,float y,float w,float h)
        {
            r.anchoredPosition = new Vector2(x,y);
            r.sizeDelta = new Vector2(w,h);
        }

        private TMP_Text Text(RectTransform parent)
        {
            var t = Rect(parent,"Label",0,0,parent.sizeDelta.x,parent.sizeDelta.y).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        private void Label(int x,int y,int w,int h,string text,int size,Color color, bool rightAlign = false)
        {
            if (labelCount == labels.Count) labels.Add(Text(panel));
            var t = labels[labelCount++];
            Place(t.rectTransform,x,y,w,h);
            t.gameObject.SetActive(true);
            t.rectTransform.SetAsLastSibling();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = rightAlign ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }

        private void Box(int x,int y,int w,int h,Color color)
        {
            if (boxCount == boxes.Count)
            {
                var rect = Rect(panel,"Surface",0,0,1,1);
                rect.gameObject.AddComponent<Image>();
                boxes.Add(rect);
            }
            var r = boxes[boxCount++];
            r.gameObject.SetActive(true);
            Place(r,x,y,w,h);
            r.SetAsLastSibling();
            r.GetComponent<Image>().color = color;
        }

        private void Button(int key,int x,int y,int w,int h,string text,bool active=false,bool enabled=true)
        {
            if (buttonCount == buttons.Count)
            {
                var rect = Rect(panel,"Action",x,y,w,h);
                buttons.Add(new Row { Image = rect.gameObject.AddComponent<Image>(), Text = Text(rect) });
            }
            var b = buttons[buttonCount++];
            b.Key = key;
            b.Enabled = enabled;
            b.Image.gameObject.SetActive(true);
            b.Image.transform.SetAsLastSibling();
            Place(b.Image.rectTransform,x,y,w,h);
            Place(b.Text.rectTransform,0,0,w-20,h);
            b.Image.color = b.Base = active ? Active : enabled ? Tile : Panel;
            b.Text.text = text;
            b.Text.fontSize = 17;
            b.Text.alignment = key >= 100 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            b.Text.color = enabled ? active ? Teal : Color.white : Dim;
        }

        internal static string Feedback(Receipt result) => result switch
        {
            Receipt.Done => "Готово",
            Receipt.Full => "Недостаточно места в трюме",
            Receipt.Funds => "Недостаточно кредитов",
            Receipt.NoSlot => "Нет подходящего свободного слота",
            Receipt.AlreadyOwned => "Уже в ангаре",
            Receipt.ShipAdded => "Корабль куплен. Выберите его при следующем входе.",
            Receipt.OwnerOnly => "Только владелец может распоряжаться имуществом",
            Receipt.Unavailable => "Действие недоступно",
            _ => ""
        };

        public void Hint(bool show)
        {
            if (prompt.gameObject.activeSelf != show) prompt.gameObject.SetActive(show);
        }

        private void Reset(Page next)
        {
            page = next;
            selected = -1;
            left = right = 0;
            notice = "";
            dirty = true;
        }

        public void Hide()
        {
            shade.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            Reset(Page.Dock);
            revision = -1;
        }

        public bool Tick(FlightSnapshot s, Vector2 pointer, bool click, bool back)
        {
            if (!panel.gameObject.activeSelf)
            {
                shade.gameObject.SetActive(true);
                panel.gameObject.SetActive(true);
                dirty = true;
            }
            if (back && page != Page.Dock) Reset(Page.Dock);
            if (revision != s.Revision || armor != s.ShipArmor)
            {
                if (revision >= 0 && revision != s.Revision)
                {
                    notice = Feedback(s.Result);
                    selected = -1;
                }
                revision = s.Revision;
                armor = s.ShipArmor;
                dirty = true;
            }
            if (dirty) Draw(s);
            for (int i = 0; i < buttonCount; i++)
            {
                var b = buttons[i];
                if (!b.Enabled) continue;
                bool over = RectTransformUtility.RectangleContainsScreenPoint(b.Image.rectTransform,pointer);
                b.Image.color = over ? new Color32(33,111,131,255) : b.Base;
                if (!over || !click) continue;
                int key = b.Key;
                dirty = true;
                notice = "";
                if (key == 0) network.ToggleDock();
                else if (key == 1) Reset(Page.Market);
                else if (key == 2) Reset(Page.Ships);
                else if (key == 3) return true;
                else if (key == 4) Reset(Page.Missions);
                else if (key == 5) network.Trade(Deal.Repair,0);
                else if (key == 6) Reset(Page.Dock);
                else if (key == 7 || key == 8)
                {
                    if (selected < 0) return false;
                    if (page == Page.Ships) network.Trade(Deal.Hull,selected);
                    else if (sale) network.Trade(Deal.Sell,selected,s.Items[selected],key == 8);
                    else network.Trade(Deal.Buy,selected);
                    selected = -1;
                }
                else if (key >= 10 && key <= 13)
                {
                    if (key <= 11) left += key == 10 ? -Rows : Rows;
                    else right += key == 12 ? -Rows : Rows;
                    selected = -1;
                }
                else if (key >= 100)
                {
                    sale = key < 200;
                    selected = key - (sale ? 100 : 200);
                }
                break;
            }
            return false;
        }

        private void Draw(FlightSnapshot s)
        {
            dirty = false;
            buttonCount = labelCount = boxCount = 0;
            Box(0,303,1100,4,Teal);
            Label(-312,256,404,46,sector.StationAt(s.Position)?.Title + "    /    ДОК",21,Teal);
            Label(253,256,520,46,$"{s.Credits:N0} кр.      <color=#FFC972>{s.Gold} зол.</color>      {s.Experience:N0} опыта",18,Color.white,true);
            Box(0,216,1028,1,Tile);
            Button(0,408,-257,212,44,"Вылететь   [B]",true);
            if (page != Page.Dock) Button(6,-420,-257,188,44,"Назад   [Esc]");
            Label(page == Page.Dock ? -120 : -12,-257,page == Page.Dock ? 780 : 610,46,notice,16,Gold);
            if (page == Page.Dock)
            {
                if (s.HostPlayerId != network.LocalId)
                    Label(-260,-106,510,46,"Торговля доступна владельцу корабля",16,Gold);
                var hull = goods.Hulls[network.HullIndex];
                Label(-260,143,500,72,hull.displayName,34,Color.white);
                Label(-260,67,500,90,$"Броня    {s.ShipArmor} / {hull.armor}\nТрюм    {s.CargoUsed} / {hull.cargoCapacity}",20,Dim);
                int price = Mathf.Max(0,hull.armor-s.ShipArmor)*goods.Config.repairPerPoint;
                Button(5,-337,-49,346,48,price > 0 ? $"Ремонт    {price} кр." : "Броня восстановлена",false,price > 0);
                Button(1,269,138,482,62,"Торговля",true);
                Button(2,269,61,482,62,"Купить корабль");
                Button(3,269,-16,482,62,"Оснащение и трюм");
                Button(4,269,-93,482,62,"Задания");
                Label(-260,-160,500,45,"Стыковка завершена.",16,Teal);
            }
            else if (page == Page.Missions)
            {
                Label(0,80,900,60,"Задания",32,Color.white);
                Label(0,12,900,60,"Здесь появятся поручения станции. Пока заданий нет.",20,Dim);
            }
            else if (page == Page.Ships) Ships(s);
            else Market(s);
            for (int i = buttonCount; i < buttons.Count; i++) buttons[i].Image.gameObject.SetActive(false);
            for (int i = labelCount; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            for (int i = boxCount; i < boxes.Count; i++) boxes[i].gameObject.SetActive(false);
        }

        private void Pager(int x,int offset,int total,int key)
        {
            if (total <= Rows) return;
            Button(key,x-46,177,40,32,"<",false,offset > 0);
            Button(key+1,x,177,40,32,">",false,offset+Rows < total);
        }

        private void Ships(FlightSnapshot s)
        {
            Label(-310,177,400,40,"ВЕРФЬ   /   КОРАБЛИ",18,Teal);
            Pager(-54,left,goods.Hulls.Length,10);
            for (int i = left; i < goods.Hulls.Length && i < left+Rows; i++)
            {
                var h = goods.Hulls[i];
                Button(200+i,-267,128-44*(i-left),486,39,h.displayName+"    ·    "+(s.Owned[i] ? "В ангаре" : $"{h.price:N0} кр."),selected == i);
            }
            if (selected < 0) { Label(270,60,468,120,"Выберите корабль для просмотра характеристик.",19,Dim); return; }
            var ship = goods.Hulls[selected];
            Label(268,129,472,56,ship.displayName,26,Color.white);
            Label(268,8,472,160,$"Броня    {ship.armor}       Скорость    {ship.maxSpeed * SpaceUnits.Metres:0.#} м/с\nОрудия    {ship.weaponSlots}       Генераторы    {ship.generalSlots}\nТрюм    {ship.cargoCapacity}\n\nСмена корабля при следующем входе.",18,Dim);
            Button(7,268,-137,470,52,s.Owned[selected] ? "Уже в ангаре" : $"Купить за {ship.price:N0} кр.",true,!s.Owned[selected] && ship.price > 0);
        }

        private void Market(FlightSnapshot s)
        {
            Box(0,20,1,326,Tile);
            Box(0,-132,1028,1,Tile);
            Label(-337,177,350,40,"ВАШ ТРЮМ    /    ПРОДАЖА",17,Teal);
            Label(207,177,380,40,"СТАНЦИЯ    /    ПОКУПКА",17,Teal);
            int total = 0;
            for (int i = 0; i < s.Items.Length; i++) if (s.Items[i] != 0) total++;
            if (left >= total) left = Mathf.Max(0,left-Rows);
            Pager(-44,left,total,10);
            Pager(490,right,goods.Config.offers.Length,12);
            if (total == 0) Label(-260,105,480,56,"В трюме пока нет товаров",18,Dim);
            int n = 0;
            for (int i = 0; i < s.Items.Length; i++)
            {
                var item = goods[s.Items[i]];
                if (item == null || n++ < left) continue;
                if (n > left+Rows) break;
                Button(100+i,-266,131-39*(n-left-1),494,35,$"{item.displayName}  ×{s.CargoSlots[i]}<pos=348>{goods.SellPrice(item):N0} кр./шт.",sale && selected == i);
            }
            for (int i = right; i < goods.Config.offers.Length && i < right+Rows; i++)
            {
                var item = goods.Config.offers[i];
                if (item) Button(200+i,266,131-39*(i-right),494,35,$"{item.displayName}<pos=354>{goods.Price(item):N0} кр.",!sale && selected == i);
            }
            if (selected < 0)
            {
                Label(0,-171,1016,48,"Выберите товар слева для продажи или справа для покупки.",17,Dim);
                return;
            }
            var chosen = sale ? goods[s.Items[selected]] : goods.Config.offers[selected];
            int price = sale ? goods.SellPrice(chosen) : goods.Price(chosen);
            Label(-265,-170,492,78,chosen.displayName + "\n" + chosen.description,16,Dim);
            Button(7,132,-170,226,48,(sale ? "Продать   +" : "Купить   −") + price + " кр.",true);
            if (sale && s.CargoSlots[selected] > 1)
                Button(8,387,-170,246,48,$"Продать стопку +{(long)price*s.CargoSlots[selected]} кр.");
        }
    }
}
