using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO.EditorTools
{
    /// <summary>
    /// Конструктор меню, панелей и кнопок HUD на сцене.
    /// Позволяет визуально выбирать, создавать и перестраивать весь HUD в стиле EVE прямо в сцене.
    /// </summary>
    public sealed class HudConstructorWindow : EditorWindow
    {
        private HudThemeConfig theme;
        private string newElementName = "New HUD Button";
        private string newElementTitle = "НОВАЯ КНОПКА";
        private HudButtonVariant newVariant = HudButtonVariant.Standard;
        private Vector2 elementSize = new Vector2(200f, 38f);
        private Vector2 scroll;

        [MenuItem("SpaceMMO/Конструктор HUD и Меню")]
        public static void Open() => GetWindow<HudConstructorWindow>("Конструктор HUD").Show();

        private void OnEnable() => FindTheme();

        private void FindTheme()
        {
            if (theme != null) return;
            theme = AssetDatabase.LoadAssetAtPath<HudThemeConfig>("Assets/Configs/UI/EveHudTheme.asset");
            if (theme == null)
            {
                var guids = AssetDatabase.FindAssets("t:HudThemeConfig");
                if (guids.Length > 0)
                    theme = AssetDatabase.LoadAssetAtPath<HudThemeConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
        }

        private void OnGUI()
        {
            FindTheme();
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Конструктор меню и HUD (SpaceMMO)", EditorStyles.boldLabel);
            theme = (HudThemeConfig)EditorGUILayout.ObjectField("Тема EVE HUD", theme, typeof(HudThemeConfig), false);

            if (theme == null && GUILayout.Button("Создать тему по умолчанию (EveHudTheme)"))
                theme = EnsureDefaultTheme();

            EditorGUILayout.Space(8);
            DrawSceneHudTree();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Создать новый элемент на сцене", EditorStyles.boldLabel);
            newElementName = EditorGUILayout.TextField("Имя объекта", newElementName);
            newElementTitle = EditorGUILayout.TextField("Текст / Заголовок", newElementTitle);
            newVariant = (HudButtonVariant)EditorGUILayout.EnumPopup("Вариант кнопки", newVariant);
            elementSize = EditorGUILayout.Vector2Field("Размер (px)", elementSize);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Кнопка HUD", GUILayout.Height(28))) CreateButtonOnScene();
            if (GUILayout.Button("+ Панель HUD", GUILayout.Height(28))) CreatePanelOnScene();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Действия со сценой", EditorStyles.boldLabel);
            if (GUILayout.Button("Применить тему ко всем HudPanel и HudButton на сцене", GUILayout.Height(26)))
                ApplyThemeToScene();

            if (GUILayout.Button("Выстроить / Восстановить весь HUD и Меню на сцене", GUILayout.Height(30)))
            {
                BuildCompleteSceneHud(theme ?? EnsureDefaultTheme());
            }
        }

        private void DrawSceneHudTree()
        {
            EditorGUILayout.LabelField("Элементы HUD и Меню на текущей сцене", EditorStyles.boldLabel);
            var hud = GameObject.Find("Prototype HUD");
            var hints = GameObject.Find("Control Hints HUD");
            var mainMenu = GameObject.Find("Main Menu Canvas");

            scroll = EditorGUILayout.BeginScrollView(scroll, EditorStyles.helpBox, GUILayout.Height(190));
            void Item(GameObject go, string label)
            {
                if (go == null) return;
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(label, EditorStyles.miniButtonLeft))
                {
                    Selection.activeGameObject = go;
                    EditorGUIUtility.PingObject(go);
                }
                bool active = GUILayout.Toggle(go.activeSelf, go.activeSelf ? "Вкл" : "Скрыт", EditorStyles.miniButtonRight, GUILayout.Width(54));
                if (active != go.activeSelf)
                {
                    Undo.RecordObject(go, "Toggle HUD Element");
                    go.SetActive(active);
                    EditorSceneManager.MarkSceneDirty(go.scene);
                }
                EditorGUILayout.EndHorizontal();
            }

            if (mainMenu != null) Item(mainMenu, "Главное меню (Main Menu Canvas)");
            if (hud != null)
            {
                Item(hud, "Корневой Canvas HUD (Prototype HUD)");
                foreach (Transform c in hud.transform)
                    Item(c.gameObject, "  • " + c.name);
            }
            if (hints != null)
            {
                Item(hints, "Подсказки и [МЕНЮ] (Control Hints HUD)");
                foreach (Transform c in hints.transform)
                    Item(c.gameObject, "  • " + c.name);
            }
            EditorGUILayout.EndScrollView();
        }

        private Transform ResolveTargetParent()
        {
            if (Selection.activeTransform is RectTransform rt) return rt;
            var hud = GameObject.Find("Prototype HUD");
            if (hud != null) return hud.transform;
            var canvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
            return canvas != null ? canvas.transform : null;
        }

        private void CreateButtonOnScene()
        {
            var parent = ResolveTargetParent();
            if (parent == null) { Debug.LogWarning("На сцене нет Canvas / Prototype HUD."); return; }
            var go = new GameObject(string.IsNullOrWhiteSpace(newElementName) ? "Hud Button" : newElementName,
                typeof(RectTransform), typeof(Image), typeof(HudButton));
            Undo.RegisterCreatedObjectUndo(go, "Create HUD Button");
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = elementSize;
            var btn = go.GetComponent<HudButton>();
            btn.theme = theme ?? EnsureDefaultTheme();
            btn.labelText = newElementTitle;
            btn.variant = newVariant;
            btn.ApplyStyle();
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        private void CreatePanelOnScene()
        {
            var parent = ResolveTargetParent();
            if (parent == null) { Debug.LogWarning("На сцене нет Canvas / Prototype HUD."); return; }
            var go = new GameObject(string.IsNullOrWhiteSpace(newElementName) ? "Hud Panel" : newElementName,
                typeof(RectTransform), typeof(Image), typeof(HudPanel));
            Undo.RegisterCreatedObjectUndo(go, "Create HUD Panel");
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(Mathf.Max(elementSize.x, 220f), Mathf.Max(elementSize.y, 140f));
            var pnl = go.GetComponent<HudPanel>();
            pnl.theme = theme ?? EnsureDefaultTheme();
            pnl.panelTitle = newElementTitle;
            pnl.ApplyStyle();
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        private void ApplyThemeToScene()
        {
            var t = theme ?? EnsureDefaultTheme();
            foreach (var p in FindObjectsByType<HudPanel>(FindObjectsInactive.Include))
            {
                Undo.RecordObject(p, "Apply HUD Theme");
                p.theme = t;
                p.ApplyStyle();
            }
            foreach (var b in FindObjectsByType<HudButton>(FindObjectsInactive.Include))
            {
                Undo.RecordObject(b, "Apply HUD Theme");
                b.theme = t;
                b.ApplyStyle();
            }
            EditorSceneManager.MarkAllScenesDirty();
        }

        public static HudThemeConfig EnsureDefaultTheme()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Configs/UI"))
                AssetDatabase.CreateFolder("Assets/Configs", "UI");
            const string path = "Assets/Configs/UI/EveHudTheme.asset";
            var t = AssetDatabase.LoadAssetAtPath<HudThemeConfig>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<HudThemeConfig>();
                AssetDatabase.CreateAsset(t, path);
            }
            if (t.font == null)
            {
                var fontGuids = AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset");
                if (fontGuids.Length > 0)
                    t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(fontGuids[0]));
            }
            EditorUtility.SetDirty(t);
            AssetDatabase.SaveAssets();
            return t;
        }

        public static void BuildCompleteSceneHud(HudThemeConfig t)
        {
            var pf = FindAnyObjectByType<PrototypeFlight>(FindObjectsInactive.Include);
            var hudGo = GameObject.Find("Prototype HUD");
            if (pf == null || hudGo == null)
            {
                Debug.LogWarning("PrototypeFlight или Prototype HUD не найдены на сцене.");
                return;
            }
            Undo.RecordObject(hudGo, "Build Scene HUD");

            // Настройка CanvasScaler HUD под все разрешения
            if (hudGo.TryGetComponent<CanvasScaler>(out var scaler))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }

            TMP_FontAsset font = t.font;

            // 1. Control Hints HUD на сцене (подсказки + кнопка [МЕНЮ])
            var hintsTr = pf.transform.Find("Control Hints HUD");
            if (hintsTr == null)
            {
                var hgo = new GameObject("Control Hints HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                hgo.transform.SetParent(pf.transform, false);
                var c = hgo.GetComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 480;
                var sc = hgo.GetComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1280f, 720f);
                sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                hintsTr = hgo.transform;
            }
            EnsurePlate(hintsTr, "Interaction Prompt", new Vector2(.5f, 0f), new Vector2(0f, 148f), new Vector2(440f, 34f), font, 15f, t.borderHover, t.panelBg, "", false);
            EnsurePlate(hintsTr, "Control Bar", new Vector2(.5f, 0f), new Vector2(0f, 13f), new Vector2(860f, 22f), font, 11.5f, t.borderIdle, t.panelBg, "[WASD] Тяга  ·  [Мышь] Обзор  ·  [E] Пульт  ·  [I] Модули  ·  [Esc] Меню", true);
            EnsurePlate(hintsTr, "Menu Button", new Vector2(0f, 1f), new Vector2(214f, -25f), new Vector2(78f, 26f), font, 12.5f, t.borderIdle, t.buttonIdle, "МЕНЮ", true, raycast: true);
            EnsurePlate(hintsTr, "Cargo Button", new Vector2(0f, 1f), new Vector2(308f, -25f), new Vector2(96f, 26f), font, 12f, t.borderIdle, t.buttonIdle, "МОДУЛИ [I]", true, raycast: true);

            // 2. Overview Panel на сцене (под камерой выбранного объекта)
            var co = hudGo.GetComponentInChildren<CrewOverview>(true);
            if (co != null)
            {
                var ov = co.transform.Find("Overview Panel") as RectTransform;
                if (ov == null)
                {
                    var ovGo = new GameObject("Overview Panel", typeof(RectTransform), typeof(Image), typeof(HudPanel));
                    ovGo.transform.SetParent(co.transform, false);
                    ov = ovGo.GetComponent<RectTransform>();
                }
                ov.anchorMin = ov.anchorMax = new Vector2(1f, 1f);
                ov.pivot = new Vector2(.5f, .5f);
                ov.anchoredPosition = new Vector2(-128f, -268f);
                ov.sizeDelta = new Vector2(232f, 244f);
                var hp = ov.GetComponent<HudPanel>() ?? ov.gameObject.AddComponent<HudPanel>();
                hp.theme = t;
                hp.panelTitle = "ОБЗОР";
                hp.headerHeight = 24f;
                hp.animateOpen = false;
                hp.ApplyStyle();

                if (ov.Find("Cols") == null)
                {
                    var cols = EveUi.Box(ov, "Cols", new Vector2(0f, 89f), new Vector2(232f, 18f), t.subHeaderBg);
                    EveUi.Text(ov, font, "КОНТАКТ<pos=155>ДИСТ.", new Vector2(10f, 89f), new Vector2(212f, 16f), 10.5f, t.textMuted, TextAlignmentOptions.Left);
                }
                if (ov.Find("Rows Clip") == null)
                {
                    var clip = EveUi.Rect(ov, "Rows Clip", new Vector2(0f, -15f), new Vector2(224f, 186f));
                    clip.gameObject.AddComponent<RectMask2D>();
                }
                if (co.Preview != null && co.Preview.panel != null)
                {
                    co.Preview.panel.anchorMin = co.Preview.panel.anchorMax = new Vector2(1f, 1f);
                    co.Preview.panel.pivot = new Vector2(1f, 1f);
                    co.Preview.panel.anchoredPosition = new Vector2(-12f, -12f);
                    co.Preview.panel.sizeDelta = new Vector2(232f, 128f);
                }
            }

            // 3. Main Menu Canvas на сцене (полностью редактируемый)
            var mmExisting = pf.transform.Find("Main Menu Canvas");
            if (mmExisting == null || mmExisting.Find("Main Frame/Menu Column/Root Page/Btn Continue") == null)
            {
                if (mmExisting != null) Object.DestroyImmediate(mmExisting.gameObject);
                var dummyShip = FindAnyObjectByType<SpaceBody>(FindObjectsInactive.Include)?.transform;
                var tmpMenu = new MainMenuUi(pf.transform, font, dummyShip, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { });
                var mmTr = pf.transform.Find("Main Menu Canvas");
                if (mmTr != null)
                {
                    foreach (var hp in mmTr.GetComponentsInChildren<HudPanel>(true)) { hp.theme = t; hp.ApplyStyle(); }
                    foreach (var hb in mmTr.GetComponentsInChildren<HudButton>(true)) { hb.theme = t; hb.ApplyStyle(); }
                    mmTr.gameObject.SetActive(false); // Скрыто в Edit Mode, активируется при старте Main Menu
                }
                // Очищаем временную камеру и RenderTexture без уничтожения созданного UI на сцене
                var prevCam = GameObject.Find("MainMenu Preview Camera");
                if (prevCam != null) Object.DestroyImmediate(prevCam);
            }

            EditorSceneManager.MarkSceneDirty(hudGo.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        private static void EnsurePlate(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
            TMP_FontAsset font, float fontSize, Color borderColor, Color bgColor, string defaultText, bool active, bool raycast = false)
        {
            var existing = parent.Find(name) as RectTransform;
            RectTransform rt = existing ?? new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            if (existing == null) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = rt.GetComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = raycast;
            var borders = new List<Image>();
            for (int i = 0; i < rt.childCount; i++)
                if (rt.GetChild(i).name == "Border" && rt.GetChild(i).TryGetComponent<Image>(out var b)) borders.Add(b);
            if (borders.Count < 4) EveUi.AddBorder(rt, borderColor, 2f);

            var lbl = rt.GetComponentInChildren<TMP_Text>(true);
            if (lbl == null)
            {
                lbl = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                lbl.rectTransform.SetParent(rt, false);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(8f, 2f);
                lbl.rectTransform.offsetMax = new Vector2(-8f, -2f);
            }
            if (font != null) lbl.font = font;
            lbl.fontSize = fontSize;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMax = fontSize;
            lbl.fontSizeMin = 9f;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.color = new Color(.88f, .94f, .98f);
            lbl.raycastTarget = false;
            if (!string.IsNullOrEmpty(defaultText)) lbl.text = defaultText;
            rt.gameObject.SetActive(active);
        }
    }
}
