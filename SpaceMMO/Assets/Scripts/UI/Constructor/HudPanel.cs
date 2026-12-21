using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// Компонент-конструктор HUD-панели на сцене. Позволяет вручную настраивать рамки,
    /// заголовок и анимацию появления прямо в Инспекторе и через окно конструктора.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform), typeof(Image))]
    public sealed class HudPanel : MonoBehaviour
    {
        public HudThemeConfig theme;
        public string panelTitle = "ПАНЕЛЬ";
        public bool showHeader = true;
        public float headerHeight = 24f;
        public float borderThickness = 1.5f;
        public bool accentBorder;
        public bool animateOpen = true;

        [SerializeField, HideInInspector] private Image background;
        [SerializeField, HideInInspector] private Image headerBar;
        [SerializeField, HideInInspector] private TMP_Text headerLabel;
        [SerializeField, HideInInspector] private Image[] borders;
        [SerializeField, HideInInspector] private CanvasGroup canvasGroup;

        private float animT = 1f;

        private void OnEnable()
        {
            ApplyStyle();
            if (Application.isPlaying && animateOpen)
            {
                animT = 0f;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
                transform.localScale = Vector3.one * 0.97f;
            }
        }

        private void OnValidate() => ApplyStyle();

        private void Update()
        {
            if (!Application.isPlaying || !animateOpen || animT >= 1f) return;
            float speed = theme != null ? theme.animSpeed : 14f;
            animT = Mathf.Min(1f, animT + Time.unscaledDeltaTime * (speed * 0.45f));
            float ease = 1f - Mathf.Pow(1f - animT, 3f);
            if (canvasGroup != null) canvasGroup.alpha = ease;
            transform.localScale = Vector3.Lerp(Vector3.one * 0.97f, Vector3.one, ease);
        }

        [ContextMenu("Применить стиль EVE")]
        public void ApplyStyle()
        {
            background ??= GetComponent<Image>();
            canvasGroup ??= GetComponent<CanvasGroup>() ?? (animateOpen ? gameObject.AddComponent<CanvasGroup>() : null);

            Color bgCol = theme != null ? theme.panelBg : EveUi.PanelBg;
            Color hdrCol = theme != null ? theme.headerBg : EveUi.HeaderBg;
            Color brdCol = theme != null ? (accentBorder ? theme.borderHover : theme.borderIdle) : (accentBorder ? EveUi.BorderHover : EveUi.BorderIdle);
            TMP_FontAsset fnt = theme != null ? theme.font : null;

            if (background != null) background.color = bgCol;

            var rt = (RectTransform)transform;
            EnsureBorders(rt, brdCol, Mathf.Max(1f, borderThickness));

            if (showHeader)
            {
                if (headerBar == null)
                {
                    var found = transform.Find("Header");
                    if (found != null) headerBar = found.GetComponent<Image>();
                }
                if (headerBar == null)
                {
                    var go = new GameObject("Header", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(transform, false);
                    headerBar = go.GetComponent<Image>();
                    headerBar.raycastTarget = false;
                }
                var hrt = headerBar.rectTransform;
                hrt.anchorMin = new Vector2(0f, 1f);
                hrt.anchorMax = new Vector2(1f, 1f);
                hrt.pivot = new Vector2(0.5f, 1f);
                hrt.anchoredPosition = Vector2.zero;
                hrt.sizeDelta = new Vector2(0f, Mathf.Max(16f, headerHeight));
                headerBar.color = hdrCol;
                headerBar.gameObject.SetActive(true);

                if (headerLabel == null)
                    headerLabel = headerBar.GetComponentInChildren<TMP_Text>(true);
                if (headerLabel == null)
                {
                    var tgo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tgo.transform.SetParent(headerBar.transform, false);
                    headerLabel = tgo.GetComponent<TMP_Text>();
                    var trt = headerLabel.rectTransform;
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = new Vector2(10f, 1f);
                    trt.offsetMax = new Vector2(-10f, -1f);
                }
                if (fnt != null) headerLabel.font = fnt;
                headerLabel.text = panelTitle;
                headerLabel.fontSize = Mathf.Clamp(headerHeight * 0.5f, 10f, 18f);
                headerLabel.color = Color.white;
                headerLabel.alignment = TextAlignmentOptions.Left;
                headerLabel.raycastTarget = false;
            }
            else if (headerBar != null)
            {
                headerBar.gameObject.SetActive(false);
            }
        }

        private void EnsureBorders(RectTransform rt, Color col, float t)
        {
            if (borders == null || borders.Length != 4 || borders[0] == null)
            {
                var found = new Image[4];
                int idx = 0;
                for (int i = 0; i < transform.childCount && idx < 4; i++)
                    if (transform.GetChild(i).name == "Border" && transform.GetChild(i).TryGetComponent<Image>(out var img))
                        found[idx++] = img;
                borders = idx == 4 ? found : EveUi.AddBorder(rt, col, t);
            }
            if (borders == null || borders.Length < 4) return;
            for (int i = 0; i < 4; i++)
            {
                if (borders[i] == null) continue;
                borders[i].color = col;
                var brt = borders[i].rectTransform;
                if (i < 2) brt.sizeDelta = new Vector2(0f, t);
                else brt.sizeDelta = new Vector2(t, 0f);
            }
        }
    }
}
