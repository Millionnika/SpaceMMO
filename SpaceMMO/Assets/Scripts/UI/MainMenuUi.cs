using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// Главное меню SpaceMMO: запуск полёта, выбор корабля в ангаре, мультиплеер, настройки и выход.
    /// Работает как со сценовыми объектами (через конструктор), так и с автосозданием при необходимости.
    /// </summary>
    public sealed class MainMenuUi : IDisposable
    {
        private Action updateLogin;
        private readonly PrototypeNetwork onlineNetwork;
        private enum Page { Root, Multiplayer, Settings }

        private readonly GameObject root;
        private readonly ServerFields serverFields;
        private readonly GameObject rootPage, mpPage, settingsPage;
        private readonly HudButton continueBtn, playBtn, hangarBtn, mpBtn, settingsBtn, quitBtn;
        private readonly HudButton hostBtn, joinBtn, crewBtn, mpBackBtn;
        private readonly HudButton vsyncBtn, fpsBtn, setBackBtn;
        private readonly TMP_Text hullTitle, hullClass, hullStats, mpStatus, vsyncLabel, fpsLabel;
        private readonly RawImage previewImage;
        private readonly Camera previewCamera;
        private readonly RenderTexture previewTexture;
        private readonly Transform fallbackModel;
        private Transform previewModel;
        private Page page;
        private float renderTimer;
        private bool canContinue = true;

        public bool Open => root != null && root.activeSelf;

        public MainMenuUi(Transform parent, TMP_FontAsset font, Transform fallbackShip,
            Action onContinue, Action onPlay, Action onHangar, Action onHost, Action onJoin, Action onCrew, Action onQuit, PrototypeNetwork network = null)
        {
            fallbackModel = fallbackShip;

            var existing = parent.Find("Main Menu Canvas");
            if (existing != null && existing.Find("Main Frame/Menu Column/Root Page/Btn Continue") != null
                && existing.Find("Main Frame/Menu Column/Root Page/Btn Play") != null)
            {
                root = existing.gameObject;
                var frame = existing.Find("Main Frame");
                var left = frame.Find("Menu Column");
                var rp = left.Find("Root Page");
                var mp = left.Find("Multiplayer Page");
                var sp = left.Find("Settings Page");
                rootPage = rp.gameObject;
                mpPage = mp.gameObject;
                settingsPage = sp.gameObject;

                continueBtn = rp.Find("Btn Continue").GetComponent<HudButton>();
                playBtn = rp.Find("Btn Play").GetComponent<HudButton>();
                hangarBtn = rp.Find("Btn Hangar").GetComponent<HudButton>();
                mpBtn = rp.Find("Btn Multiplayer").GetComponent<HudButton>();
                settingsBtn = rp.Find("Btn Settings").GetComponent<HudButton>();
                quitBtn = rp.Find("Btn Quit").GetComponent<HudButton>();

                mpStatus = mp.Find("Status").GetComponent<TMP_Text>();
                hostBtn = mp.Find("Btn Host").GetComponent<HudButton>();
                joinBtn = mp.Find("Btn Join").GetComponent<HudButton>();
                crewBtn = mp.Find("Btn Crew").GetComponent<HudButton>();
                mpBackBtn = mp.Find("Btn Back").GetComponent<HudButton>();

                vsyncLabel = sp.Find("VSync Label").GetComponent<TMP_Text>();
                fpsLabel = sp.Find("FPS Label").GetComponent<TMP_Text>();
                vsyncBtn = sp.Find("Btn VSync").GetComponent<HudButton>();
                fpsBtn = sp.Find("Btn FPS").GetComponent<HudButton>();
                setBackBtn = sp.Find("Btn Back").GetComponent<HudButton>();

                var right = frame.Find("Ship Column");
                hullTitle = right.Find("Hull Title").GetComponent<TMP_Text>();
                hullClass = right.Find("Hull Class").GetComponent<TMP_Text>();
                hullStats = right.Find("Hull Stats").GetComponent<TMP_Text>();
                previewImage = right.Find("Ship Preview").GetComponent<RawImage>();
            }
            else
            {
                if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);
                var go = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
                root = go;
                go.transform.SetParent(parent, false);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 850;
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                go.GetComponent<Image>().color = new Color32(4, 10, 18, 252);

                var frame = CreatePanel(go.transform, "Main Frame", Vector2.zero, new Vector2(920, 520), "КОСМИЧЕСКИЙ РУБЕЖ   /   SpaceMMO", 54f, font);

                EveUi.Text(frame, font, $"v{Application.version}  ·  протокол {PrototypeNetwork.Protocol}",
                    new Vector2(308, 233), new Vector2(270, 32), 14, Color.white, TextAlignmentOptions.Right);
                var left = CreatePanel(frame, "Menu Column", new Vector2(-280, -24), new Vector2(310, 412), "КОМАНДНЫЙ МОСТИК", 26f, font);
                rootPage = EveUi.Rect(left, "Root Page", Vector2.zero, left.sizeDelta).gameObject;
                mpPage = EveUi.Rect(left, "Multiplayer Page", Vector2.zero, left.sizeDelta).gameObject;
                settingsPage = EveUi.Rect(left, "Settings Page", Vector2.zero, left.sizeDelta).gameObject;

                continueBtn = CreateBtn(rootPage.transform, "Btn Continue", new Vector2(0, 134), new Vector2(266, 44), "ПРОДОЛЖИТЬ", HudButtonVariant.Accent, font);
                playBtn = CreateBtn(rootPage.transform, "Btn Play", new Vector2(0, 82), new Vector2(266, 40), "В ПОЛЁТ", HudButtonVariant.Standard, font);
                hangarBtn = CreateBtn(rootPage.transform, "Btn Hangar", new Vector2(0, 34), new Vector2(266, 40), "ВЫБРАТЬ КОРАБЛЬ", HudButtonVariant.Standard, font);
                mpBtn = CreateBtn(rootPage.transform, "Btn Multiplayer", new Vector2(0, -14), new Vector2(266, 40), "МУЛЬТИПЛЕЕР", HudButtonVariant.Standard, font);
                settingsBtn = CreateBtn(rootPage.transform, "Btn Settings", new Vector2(0, -62), new Vector2(266, 40), "НАСТРОЙКИ", HudButtonVariant.Standard, font);
                quitBtn = CreateBtn(rootPage.transform, "Btn Quit", new Vector2(0, -148), new Vector2(266, 40), "ВЫХОД", HudButtonVariant.Danger, font);

                mpStatus = EveUi.Text(mpPage.transform, font, "Соло-режим", new Vector2(0, 134), new Vector2(270, 24), 13, EveUi.Accent);
                mpStatus.name = "Status";
                hostBtn = CreateBtn(mpPage.transform, "Btn Host", new Vector2(0, 82), new Vector2(266, 42), "ЗАПУСТИТЬ ХОСТ", HudButtonVariant.Accent, font);
                joinBtn = CreateBtn(mpPage.transform, "Btn Join", new Vector2(0, 28), new Vector2(266, 42), "ВОЙТИ (СВОЙ КОРАБЛЬ)", HudButtonVariant.Standard, font);
                crewBtn = CreateBtn(mpPage.transform, "Btn Crew", new Vector2(0, -26), new Vector2(266, 42), "ВОЙТИ В ЭКИПАЖ", HudButtonVariant.Standard, font);
                mpBackBtn = CreateBtn(mpPage.transform, "Btn Back", new Vector2(0, -148), new Vector2(266, 42), "НАЗАД", HudButtonVariant.Standard, font);

                vsyncLabel = EveUi.Text(settingsPage.transform, font, "", new Vector2(0, 122), new Vector2(270, 24), 13, EveUi.Accent);
                vsyncLabel.name = "VSync Label";
                vsyncBtn = CreateBtn(settingsPage.transform, "Btn VSync", new Vector2(0, 82), new Vector2(266, 42), "ВЕРТ. СИНХР. (VSYNC)", HudButtonVariant.Standard, font);
                fpsLabel = EveUi.Text(settingsPage.transform, font, "", new Vector2(0, 24), new Vector2(270, 24), 13, EveUi.Accent);
                fpsLabel.name = "FPS Label";
                fpsBtn = CreateBtn(settingsPage.transform, "Btn FPS", new Vector2(0, -16), new Vector2(266, 42), "ЛИМИТ FPS", HudButtonVariant.Standard, font);
                setBackBtn = CreateBtn(settingsPage.transform, "Btn Back", new Vector2(0, -148), new Vector2(266, 42), "НАЗАД", HudButtonVariant.Standard, font);

                var right = CreatePanel(frame, "Ship Column", new Vector2(162, -24), new Vector2(544, 404), "АКТИВНЫЙ КОРАБЛЬ И УПРАВЛЕНИЕ", 26f, font);
                var prevGo = new GameObject("Ship Preview", typeof(RectTransform), typeof(RawImage));
                prevGo.transform.SetParent(right, false);
                previewImage = prevGo.GetComponent<RawImage>();
                previewImage.rectTransform.anchoredPosition = new Vector2(-128, 72);
                previewImage.rectTransform.sizeDelta = new Vector2(248, 178);

                hullTitle = EveUi.Text(right, font, "Искра", new Vector2(128, 134), new Vector2(250, 34), 24, EveUi.Gold, TextAlignmentOptions.Left);
                hullTitle.name = "Hull Title";
                hullClass = EveUi.Text(right, font, "", new Vector2(128, 104), new Vector2(250, 22), 14, EveUi.Accent, TextAlignmentOptions.Left);
                hullClass.name = "Hull Class";
                hullStats = EveUi.Text(right, font, "", new Vector2(128, 22), new Vector2(250, 128), 14, new Color(.86f, .93f, .98f), TextAlignmentOptions.TopLeft);
                hullStats.name = "Hull Stats";

                var hintBox = EveUi.Box(right, "Controls Box", new Vector2(0, -112), new Vector2(506, 132), EveUi.SubPanelBg).rectTransform;
                EveUi.AddBorder(hintBox, EveUi.BorderIdle, 1f);
                EveUi.Text(hintBox, font,
                    "<color=#63ECD7>WASD / Мышь</color> — полёт и обзор   ·   <color=#63ECD7>Z / C</color> — высота ±250 м\n" +
                    "<color=#63ECD7>V</color> — кабина / изометрия   ·   <color=#63ECD7>E</color> — занять пульт\n" +
                    "<color=#63ECD7>G</color> — прицел турели   ·   <color=#63ECD7>Space / ЛКМ</color> — огонь   ·   <color=#63ECD7>B / I / M</color> — док / трюм / карта",
                    Vector2.zero, new Vector2(484, 108), 13f, new Color(.86f, .92f, .97f), TextAlignmentOptions.Center);
            }

            previewTexture = new RenderTexture(512, 384, 24);
            previewImage.texture = previewTexture;
            previewCamera = new GameObject("MainMenu Preview Camera", typeof(Camera)).GetComponent<Camera>();
            previewCamera.transform.position = new Vector3(0, -1650, 0);
            previewCamera.orthographic = true;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = EveUi.SubPanelBg;
            previewCamera.farClipPlane = 80;
            previewCamera.cullingMask = 1;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = false;
            previewCamera.useOcclusionCulling = false;
            previewCamera.enabled = false;
            if (previewCamera.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var uac))
            {
                uac.renderShadows = false;
                uac.renderPostProcessing = false;
                uac.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
                uac.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
                uac.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
            }
            previewCamera.targetTexture = previewTexture;

            continueBtn.SetClickHandler(() => { if (canContinue) onContinue?.Invoke(); });
            playBtn.SetClickHandler(onPlay);
            hangarBtn.SetClickHandler(onHangar);
            onlineNetwork = network;
            mpBtn.SetText("ОНЛАЙН");
            mpBtn.ApplyStyle();
            var local = rootPage.transform.Find("Btn Local")?.GetComponent<HudButton>()
                ?? CreateBtn(rootPage.transform, "Btn Local", new Vector2(0, -62),
                new Vector2(266, 40), "ЛОКАЛЬНЫЙ СЕРВЕР", HudButtonVariant.Standard, font);
            local.SetClickHandler(() => ShowPage(Page.Multiplayer));
            ((RectTransform)settingsBtn.transform).anchoredPosition = new Vector2(0, -110);
            ((RectTransform)quitBtn.transform).anchoredPosition = new Vector2(0, -158);
            crewBtn.gameObject.SetActive(false);
            settingsBtn.SetClickHandler(() => { RefreshSettings(); ShowPage(Page.Settings); });
            quitBtn.SetClickHandler(onQuit);

            if (network != null)
            {
                serverFields = new ServerFields(mpPage.transform, font, network, 94, localMode: true);
                mpStatus.rectTransform.anchoredPosition = new Vector2(0, 149);



                hostBtn.SetClickHandler(() => serverFields.Start(onHost, true));
                joinBtn.SetClickHandler(() => serverFields.Start(onJoin));
                crewBtn.SetClickHandler(() => serverFields.Start(onCrew));
            }
            mpBackBtn.SetClickHandler(() => ShowPage(Page.Root));

            vsyncBtn.SetClickHandler(() => { GameSettings.SetVSync(!GameSettings.VSync); RefreshSettings(); });
            fpsBtn.SetClickHandler(() => { GameSettings.CycleFps(); RefreshSettings(); });
            setBackBtn.SetClickHandler(() => ShowPage(Page.Root));

            ShowPage(Page.Root);
            RefreshSettings();
        }

        internal void ConfigureOnline(TMP_FontAsset font, HullDefinition[] hulls, int shield,
            Action<HullDefinition,Guid> launch)
        {
            var account = EveUi.Rect(mpPage.transform.parent, "Account", Vector2.zero, new Vector2(310, 412));
            var credentials = EveUi.Rect(account, "Credentials", Vector2.zero, account.sizeDelta);
            var selection = EveUi.Rect(account, "Hangar", Vector2.zero, account.sizeDelta);
            var message = EveUi.Text(account, font, "", new Vector2(0, -56), new Vector2(292, 32), 12, EveUi.Accent);
            var online = new ServerFields(credentials, font, onlineNetwork, 112);
            var login = ServerFields.Create(credentials, font, 60, "Логин и ник · латиница, цифры и _", 0, 262, "", 32);
            var password = ServerFields.Create(credentials, font, 8, "Пароль · от 5 символов", 0, 262, "", 128);
            password.contentType = TMP_InputField.ContentType.Password;
            password.asteriskChar = '*';
            var shipName = EveUi.Text(selection, font, "", new Vector2(0, 75), new Vector2(270, 44), 18, Color.white);
            PilotService.Login session = null;
            HullDefinition[] choices = null;
            int index = 0;
            bool busy = false;

            void Button(Transform parent, string title, float y, Action click, bool accent = false)
            {
                CreateBtn(parent, title, new Vector2(0, y), new Vector2(266, 36), title,
                    accent ? HudButtonVariant.Accent : HudButtonVariant.Standard, font).SetClickHandler(click);
            }
            const string initialStatus = "Статус сервера: проверить";
            var status = CreateBtn(credentials, "Server Status", new Vector2(0, 162), new Vector2(262, 28),
                initialStatus, HudButtonVariant.Standard, font);
            int checkVersion = 0;
            bool checking = false;
            status.SetClickHandler(async () =>
            {
                if (busy || checking) return;
                int version = ++checkVersion;
                checking = true;
                status.SetText("Статус сервера: проверка…");
                message.text = "";
                bool ok = false;
                string detail = "";
                try { ok = await online.CheckStatus(); }
                catch (PilotService.InvitationException) { detail = "Сертификат не совпал. Обновите код сервера"; }
                catch (PilotService.ServiceException e)
                {
                    detail = e.Code == System.Net.HttpStatusCode.ServiceUnavailable
                        ? "Сервис доступен. Проверьте игровой порт и запуск сервера"
                        : $"Сервис ответил HTTP {(int)e.Code}";
                }
                catch (Exception e) when (e is System.Net.Http.HttpRequestException || e is OperationCanceledException ||
                    e is InvalidOperationException || e is FormatException)
                {
                    detail = e is OperationCanceledException ? "Нет ответа по HTTPS 8443" : "Ошибка подключения к сервису аккаунтов";
                }
                finally
                {
                    if (status && version == checkVersion)
                    {
                        checking = false;
                        status.SetText(ok
                            ? "Статус сервера: <color=#56E879>Онлайн</color>"
                            : "Статус сервера: <color=#FFDF52>Нет связи</color>");
                        message.text = online.Status(detail);
                    }
                }
            });
            bool remember = false;
            var check = CreateBtn(credentials, "Remember", new Vector2(0, -26), new Vector2(262, 28),
                "", HudButtonVariant.Standard, font);
            void RefreshCheck()
            {
                check.SetText((remember ? "[x] " : "[  ] ") + "Запомнить логин и пароль");
                check.ApplyStyle();
            }
            void Restore()
            {
                checkVersion++;
                checking = false;
                status.SetText(initialStatus);
                remember = SavedLogin.Read(online.LoginKey, out var user, out var secret);
                login.text = user;
                password.text = secret;
                message.text = "";
                RefreshCheck();
            }
            online.EndpointChanged += Restore;
            check.SetClickHandler(() =>
            {
                if (busy) return;
                if (remember && !SavedLogin.Forget(online.LoginKey))
                {
                    message.text = "Не удалось удалить сохранённый пароль";
                    return;
                }
                remember = !remember;
                RefreshCheck();
            });
            updateLogin = () =>
            {
                if (!credentials.gameObject.activeInHierarchy || busy) return;
                var error = online.Status(null);
                if (error != null) message.text = error;
                if (UnityEngine.InputSystem.Keyboard.current?.tabKey.wasPressedThisFrame != true) return;
                var next = login.isFocused ? password : login;
                next.Select();
                next.ActivateInputField();
            };
            void Pick(int delta)
            {
                index = (index + delta) % choices.Length;
                shipName.text = $"{choices[index].displayName}   {index+1}/{choices.Length}";
                SetShip(choices[index], shield);
            }
            async void SignIn(bool register)
            {
                if (busy) return;
                busy = true;
                message.text = "Подключение…";
                try
                {
                    online.SetEnabled(false);
                    login.interactable = password.interactable = false;
                    var user = login.text.Trim();
                    var secret = password.text;
                    var job = PilotService.Authenticate(user, secret, register);
                    password.text = "";
                    session = await job;
                    if (!account) return;
                    choices = session.hulls.Length == 0 ? new[] { hulls[0] } :
                        Array.FindAll(hulls, h => Array.IndexOf(session.hulls, h.id) >= 0);
                    if (choices.Length == 0) { message.text = "Обновите клиент игры"; return; }
                    message.rectTransform.anchoredPosition = new Vector2(0, 135);
                    message.text = remember && !SavedLogin.Save(online.LoginKey, user, secret)
                        ? "Вход выполнен. Пароль не сохранён" : "СЕРВЕРНЫЙ АНГАР";
                    credentials.gameObject.SetActive(false);
                    selection.gameObject.SetActive(true);
                    index = 0;
                    Pick(0);
                }
                catch (Exception e)
                {
                    if (message) message.text = (e as PilotService.ServiceException)?.Code switch
                    {
                        System.Net.HttpStatusCode.Conflict => "Логин занят",
                        System.Net.HttpStatusCode.Unauthorized => "Неверный логин или пароль",
                        System.Net.HttpStatusCode.BadRequest => "Логин от 3 символов, пароль от 5",
                        (System.Net.HttpStatusCode)429 => "Слишком много попыток. Подождите",
                        _ when e is PilotService.InvitationException => "Сертификат не совпал. Обновите код сервера",
                        _ when e is System.OperationCanceledException => "Сервер не ответил. Проверьте VPN и адрес",
                        _ when e is System.Net.Http.HttpRequestException => "Проверьте сеть и свежий код сервера",
                        _ => "Сервис аккаунтов недоступен"
                    };
                }
                finally
                {
                    busy = false;
                    if (account)
                    {
                        online.SetEnabled(true);
                        login.interactable = password.interactable = true;
                    }
                }
            }
            Button(credentials, "ВОЙТИ", -89, () => { if (!busy && !checking) online.Start(() => SignIn(false)); }, true);
            Button(credentials, "РЕГИСТРАЦИЯ", -133, () => { if (!busy && !checking) online.Start(() => SignIn(true)); });
            Button(selection, "СЛЕДУЮЩИЙ КОРАБЛЬ", 12, () => Pick(1));
            Button(selection, "ВЫЛЕТЕТЬ", -46, () => launch(choices[index], Guid.Parse(session.ticket)), true);
            Button(account, "НАЗАД / ВЫЙТИ", -177, async () =>
            {
                if (busy) return;
                password.text = "";
                account.gameObject.SetActive(false);
                ShowPage(Page.Root);
                if (session == null) return;
                string ticket = session.ticket;
                session = null;
                try { await PilotService.Logout(ticket); }
                catch (Exception) { Debug.LogWarning("Билет входа истечёт автоматически."); }
            });
            account.gameObject.SetActive(false);
            ((RectTransform)hostBtn.transform).anchoredPosition = new Vector2(0, -4);
            ((RectTransform)joinBtn.transform).anchoredPosition = new Vector2(0, -52);
            ((RectTransform)crewBtn.transform).anchoredPosition = new Vector2(0, -100);
            ((RectTransform)mpBackBtn.transform).anchoredPosition = new Vector2(0, -148);
            joinBtn.SetText("ВОЙТИ НА ЛОКАЛЬНЫЙ ХОСТ");
            joinBtn.ApplyStyle();
            mpBtn.SetClickHandler(() =>
            {
                rootPage.SetActive(false);
                account.gameObject.SetActive(true);
                selection.gameObject.SetActive(false);
                credentials.gameObject.SetActive(true);
                message.rectTransform.anchoredPosition = new Vector2(0, -56);
                Restore();
            });
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 pos, Vector2 size, string title, float hdrH, TMP_FontAsset font)
        {
            var rt = EveUi.Rect(parent, name, pos, size);
            rt.gameObject.AddComponent<Image>();
            var panel = rt.gameObject.AddComponent<HudPanel>();
            panel.panelTitle = title;
            panel.headerHeight = hdrH;
            panel.ApplyStyle();
            if (font != null)
            {
                var lbl = rt.Find("Header")?.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.font = font;
            }
            return rt;
        }

        private static HudButton CreateBtn(Transform parent, string name, Vector2 pos, Vector2 size, string text, HudButtonVariant variant, TMP_FontAsset font)
        {
            var rt = EveUi.Rect(parent, name, pos, size);
            rt.gameObject.AddComponent<Image>();
            var btn = rt.gameObject.AddComponent<HudButton>();
            btn.labelText = text;
            btn.variant = variant;
            btn.ApplyStyle();
            if (font != null)
            {
                var lbl = btn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.font = font;
            }
            return btn;
        }

        public void SetContinueAvailable(bool available)
        {
            canContinue = available;
            if (continueBtn != null)
            {
                continueBtn.variant = available ? HudButtonVariant.Accent : HudButtonVariant.Standard;
                continueBtn.SetText(available ? "ПРОДОЛЖИТЬ" : "ПРОДОЛЖИТЬ (НЕТ СОХР.)");
                continueBtn.ApplyStyle();
                if (continueBtn.TryGetComponent<CanvasGroup>(out var cg) || (cg = continueBtn.gameObject.AddComponent<CanvasGroup>()) != null)
                    cg.alpha = available ? 1f : 0.45f;
            }
            if (playBtn != null)
            {
                playBtn.variant = available ? HudButtonVariant.Standard : HudButtonVariant.Accent;
                playBtn.SetText(available ? "В ПОЛЁТ (НОВЫЙ СТАРТ)" : "В ПОЛЁТ");
                playBtn.ApplyStyle();
            }
        }

        private void ShowPage(Page p)
        {
            page = p;
            rootPage.SetActive(p == Page.Root);
            mpPage.SetActive(p == Page.Multiplayer);
            settingsPage.SetActive(p == Page.Settings);
        }

        private void RefreshSettings()
        {
            if (vsyncLabel != null) vsyncLabel.text = "VSync: " + (GameSettings.VSync ? "Вкл" : "Выкл");
            if (fpsLabel != null) fpsLabel.text = GameSettings.VSync ? "Лимит FPS: VSync" : "Лимит FPS: " + GameSettings.FpsLabel();
        }

        public void SetShip(HullDefinition hull, int baseShield)
        {
            if (hull == null) return;
            hullTitle.text = hull.displayName;
            hullClass.text = hull.shipClass;
            string weaponKind = hull.startingWeapons != null && hull.startingWeapons.Length > 0 && hull.startingWeapons[0] != null && hull.startingWeapons[0].weapon != null && hull.startingWeapons[0].weapon.kind == WeaponKind.Missile
                ? "Ракетные залпы" : "Рельсотроны";
            hullStats.text =
                $"Броня: {hull.armor}   ·   Щит: {hull.shield + baseShield}\n" +
                $"Скорость: {hull.maxSpeed * SpaceUnits.Metres:0.#} м/с   ·   Поворот: {hull.turnRate:0}°/с\n" +
                $"Вооружение: {weaponKind} ({hull.weaponSlots})\n" +
                $"Трюм: {hull.cargoCapacity}";

            if (previewModel != null) UnityEngine.Object.Destroy(previewModel.gameObject);
            previewModel = ContactPreview.CopyModel(hull.hullModel != null ? hull.hullModel.transform : fallbackModel, previewCamera);
            previewModel.localPosition = Vector3.forward * 28f;
            previewModel.localRotation = Quaternion.Euler(24f, 45f, 0f);
            var bounds = new Bounds(previewModel.position, Vector3.zero);
            foreach (var mr in previewModel.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(mr.bounds);
            previewModel.position += previewModel.position - bounds.center;
            previewCamera.orthographicSize = Mathf.Max(.2f, bounds.extents.magnitude * 1.15f);
            if (Open) previewCamera.Render();
        }

        public void SetVisible(bool visible, string status = null)
        {
            if (root != null && root.activeSelf != visible) root.SetActive(visible);
            if (previewCamera != null) previewCamera.enabled = false;
            if (visible)
            {
                ShowPage(Page.Root);
                RefreshSettings();
                renderTimer = 0f;
            }
            if (!string.IsNullOrEmpty(status) && mpStatus != null) mpStatus.text = status;
        }

        public void Tick(string status)
        {
            if (!Open) return;
            updateLogin?.Invoke();
            if (serverFields != null) status = serverFields.Status(status);
            if (mpStatus != null && mpStatus.text != status) mpStatus.text = status;
            if (previewModel != null) previewModel.Rotate(0f, 18f * Time.unscaledDeltaTime, 0f, Space.World);
            if (previewCamera != null)
            {
                renderTimer -= Time.unscaledDeltaTime;
                if (renderTimer <= 0f)
                {
                    renderTimer = 0.04f;
                    previewCamera.Render();
                }
            }
        }

        public void Dispose()
        {
            if (previewModel != null) UnityEngine.Object.Destroy(previewModel.gameObject);
            if (previewCamera != null) UnityEngine.Object.Destroy(previewCamera.gameObject);
            if (previewTexture != null) UnityEngine.Object.Destroy(previewTexture);
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }
}
