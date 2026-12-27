# Журнал изменений SpaceMMO

[Навигация](../README.md) · [Следующие этапы](../ROADMAP.md) · [Результаты проверок](LOAD_TESTS.md)

## 27.12.2026

- 0.4.3 · Добавлена повторная проверка HTTPS через системный прокси и диагностика проблем с приглашением, таймаутом и доступностью игрового порта.

- 0.4.2 · Меню показывает версию и протокол. Запуск из Unity обновляет устаревшую сборку сервера. При сокращении слотов лишние орудия переходят в трюм, остаток сохраняется в профиле.

- В конструкторах кораблей и мобов появился список классов корабля. В обзоре у каждого класса свой значок, NPC выделены красным, игроки серым.

- Объединены настройки классов размера для кораблей, мобов и объектов. Обновлены названия классов без изменения габаритов карточек.
- Добавлена проверка сервера до входа и ожидание первого снимка корабля.
- Документация разделена по назначению. Этот журнал продолжает VERSIONS.md.

## 26.12.2026

- Т1–Т3. Добавлены дисковая очередь профилей, постоянные ID секторов и освобождение материалов.
- Т4 и Т4.1. Оптимизированы обновления HUD, добавлены фоновая запись и восстановление мира.
- Смена оснащения ограничена доком. Реализовано перетаскивание между трюмом и слотами.

## После этапа 6.5 · протокол 34

- Реализован стенд 7.0–7.3 с выделенным сервером, аккаунтами, PostgreSQL и сохранением мира.
- Добавлены интернет-подключение, разделы «Онлайн» и «Локальный сервер», взаимодействие кораблей игроков и управление высотой.
- Разделены обязанности PrototypeFlight и PrototypeNetwork. Обновлена структура каталогов.

## Архив выпусков

Ниже приведены сведения на момент выпуска. Текущие пути и версии см. в [карте проекта](../PROJECT_MAP.md).

## Этап 6.5 · Янтарь

- Добавлен сектор Amber, две пары врат и проверка шести направлений через -spaceRouteTest в Development-сборке. Протокол остаётся 30, обновите карты у всех участников.
- Проверены три локальных процесса с двумя кораблями. Результаты и команды в SpaceMMO/LOAD_TESTS.md.

## Этап 6.4 · протокол 30

- Перелёты через F с экипажем, независимые сектора и сохранение местоположения по корпусам. Клиент и сервер обновлять одновременно.
- Для удалённых пилотов сервер хранит профили в Profiles/Server. Сценарии проверки в SpaceMMO/LOAD_TESTS.md.

## v0.4.1 — 2026-12-22
- **Настоящий слой фона (`Backdrop`) и глубина планеты `Tinniuq`**:
  - `PrototypeFlight.cs`: добавлена выделенная базовая URP-камера `Backdrop Camera` (`cullingMask = Backdrop`, `farClipPlane = 2400`, Skybox), а `flightCamera`, `windowCamera` и `interiorCamera` переведены в стек `Overlay` с исключением слоя `Backdrop` — объекты фона (планета, туманности, звезда) всегда рисуются строго позади кораблей, станций, щитов и снарядов. Расширена `farClipPlane` у `windowCamera` до `600`.
  - `Tinniuq/Object.asset`: заданы слой `9` (`Backdrop`) и высота `elevation: -115` при `radius: 100`, чтобы верхний полюс планеты (`-15`) находился ниже плоскости полёта (`Y = 0`) и не резался сеткой и камерой.
  - `SpaceObjectWindow.cs`: при включении флага «Слой фона» автоматически назначается слой `Backdrop` и глубина `elevation` ниже радиуса объекта.
- **Исправление `NullReferenceException` в `ProjectileView.cs:444`**:
  - `ProjectileView.cs`: чтение `gun.salvoCount` и сбор многоцелевого залпа перенесены внутрь проверки `if (isMissile && visible)`, поэтому пустые слоты оружия (`gun == null`) больше не вызывают `NullReferenceException` в `LateUpdate()`.

## v0.4.0 — 2026-12-21
- **Скрытие пустых панелей и адаптивная позиция кнопок меню/модулей**:
  - `PrototypeMinimap.cs`: панель `targetStatus` скрыта, пока игрок не за пультом или пока рядом/в захвате нет контактов (`!selected && contacts.Count == 0`); добавлено свойство `IsMapVisible`.
  - `CrewOverview.cs`: панель «ОБЗОР» скрывается, когда в радиусе сенсоров нет ни одного контакта и не осматривается объект.
  - `ControlHintsHud.cs` и `PrototypeFlight.cs`: пока миникарта скрыта (`!minimap.IsMapVisible`), кнопки `«МЕНЮ»` и `«МОДУЛИ [I]»` плавно смещаются в левый верхний угол экрана; при открытии миникарты возвращаются вплотную справа от неё.
- **Увеличение числа врагов в секторе**:
  - `PrototypeFlight.cs`, `PatrolPresentation.cs`, `SectorPatrols.cs`, `CrewOverview.cs`: количество патрулей увеличено с 9 (18 кораблей) до 15 (30 кораблей — лёгкие перехватчики, эскорт и тяжёлые), масштабирование уровней, моделей и типов в «ОБЗОР» привязано к пропорциональным тирам без жёсткого индекса `9`.
- **Многоцелевой огонь (до 8 целей одновременно, включая ракеты)**:
  - `RailgunConfig.cs` и `MissilePodConfig.asset`: добавлено поле `maxTargets` (`1..8`) и свойство `EffectiveMaxTargets` (для ракет — `8` целей одновременно). `RailState` хранит до 8 активных целей (`Target` + `Multi0..Multi6`).
  - `DroneCombat.cs` и `PrototypeNetwork.cs`: реализован сбор до 8 живых целей в дальности оружия (`CollectTargets`) с независимым расчётом попаданий, урона и сериализацией по сети.
  - `ProjectileView.cs`: пул ракет на слот увеличен до `MaxSalvo = 8`; при нескольких целях ракеты распределяются по всем захваченным целям и летят по EVE-спиралям одновременно.

## v0.3.9 — 2026-12-21
- **Динамический размер и чёткость маркера выделения цели**:
  - `PatrolPresentation.cs`: вычисление визуального радиуса каждого корабля НПС (`ComputeVisualRadius`, `IndicatorScale`) поверх корпуса и энергощита.
  - `PrototypeFlight.cs`: `targetIndicator` больше не зафиксирован на `1.25`, а масштабируется под габариты выбранной цели (`IndicatorScale`) с толщиной линии `0.085`.
- **Исправление потери цели, блокировки огня и простоев автопилота (`AUTO`)**:
  - `DroneCombat.cs`: промах больше не обнуляет `rail.Target = 0` (турель продолжает вести цель); при входе в безопасную зону (`SetProtected(true)`) вызывается `HoldFire()` вместо `Disengage()`, поэтому пролёт рядом со станцией больше не сбрасывает `AUTO` и цель.
  - `FlightAuthority.cs`, `ShipSimulation.cs`, `CrewOverview.cs`: включение `AUTO` и удержание цели разрешены из любой точки (включая безопасную зону — оружие автоматически ждёт выхода из неё); `Nearest(allowBeyondSensors: true)` находит цели даже дальше `SensorRange` (`60 км`); сближение на дальних дистанциях идёт на полной скорости `Ship.MaxSpeed`; переключение цели в `SelectTarget()` сразу перенаправляет огонь и преследование `AUTO`.
  - `SpaceBody.cs`: в `SteerAroundObstacles` усилен тангенциальный облёт и добавлена защита от взаимного гашения векторов при нескольких препятствиях впереди — автопилот не «залипает» и не встаёт перед объектами.

## v0.3.8 — 2026-12-21
- **Исправление визуального заполнения полос щита и брони (HUD)**:
  - `EveUi.cs`: добавлен кэшированный белый 1x1-спрайт `SolidSprite` для корректной работы `Image.Type.Filled`.
  - `PrototypeMinimap.cs`: в `SetupBar()` для полос `shipShield`, `shipArmor`, а также `trail` назначен `EveUi.SolidSprite` вместо `null` — ранее при `sprite == null` Unity игнорировала `fillAmount` и рисовала полосы на 100% ширины при любом уровне урона.

## v0.3.7 — 2026-12-21
- **Исправление срыва автопилота (`0.0 км/с`)**:
  - `PrototypeFlight.cs`: в `ReadPilotCommand()` убрана генерация синтетического ввода `pitchCmd` от остаточного наклона носа (`currentPitch > 0.5°`) в режиме указателя/тактической камеры — раньше этот ненулевой `Pitch` делал `command.IsActive == true` и ежекадрово сбрасывал `RouteActive` и `OrbitActive`.
  - `ShipSimulation.cs` и `FlightAuthority.cs`: добавлено свойство `PilotCommand.BreaksAutopilot` (`Throttle / Turn / Strafe`), чтобы выравнивание высоты или тангажа не отменяло маршрут и боевую орбиту автопилота.
- **Автоматическое превью цели при выборе автопилотом**:
  - `FlightAuthority.cs`: `SetAutoFire()`, `AssignNearestWaiting()` и `StepShip()` (режим `AUTO`) теперь синхронно выставляют `PilotTarget` и `Combat.Target` на выбранную цель, а не только `Rails[i].Target`.
  - `PrototypeFlight.cs` и `ContactPreview.cs`: добавлен фолбэк на активную цель орудий (`state.Rails[i].Target`), а также гарантированное включение панели `ContactPreview`, благодаря чему 3D-превью цели над «ОБЗОР» отображается всегда, как только цель взята игроком или автопилотом.

## v0.3.6 — 2026-12-21
- **Устранение кружения НПС на старте и при респавне**:
  - `DroneOrbit.cs`: в конструкторе и `SetTime()` добавлена мгновенная синхронизация `Heading`, `smoothedDesired`, `smoothedFacing` и обнуление `angularVelocity` по касательной патрульной орбиты; в режиме патрулирования (`!engaged`) НПС теперь идут строго по касательной эллипса `ellipseVel + toHome * 0.75f` без завышенной минимальной скорости `1.6`, которая заставляла их кружиться вокруг точки.
- **Агрессивность и активное преследование игрока по `MobDefinition`**:
  - `SectorPatrols.cs`, `FlightAuthority.cs`, `PrototypeFlight.cs`, `OpenSpace.unity`: все патрули сектора (а не только первый учебный дрон) теперь используют массив `patrolMobs` (`Fox`, `Raider`, `Viper`, `Bastion`) с их реальными параметрами `MobDisposition.Aggressive`, `detectionRange = 30`, `pursuitRange = 80`, `tactic` и вооружением, а также поддержкой напарника по звену (`wingAggro`). По умолчанию увеличены `alertRange` до `28` и `patrolMotion.pursuitRange` до `75`.
  - `DroneOrbit.cs` и `Raider.asset`: при обнаружении цели дальше `preferredRange * 1.15f` НПС переходят в форсированное сближение (`1.18x` скорости) без холостых уклонений, а для `Raider` включена тактика `MobTactic.Chase`.

## v0.3.5 — 2026-12-21
- **Кнопка «ПРОДОЛЖИТЬ» и сохранение активного корпуса**:
  - `PilotProfile.cs`: добавлены `lastHull`, `HasSavedFile()` и принудительное сохранение при вылете / возврате в меню (`Flush(actor, true)`).
  - `MainMenuUi.cs` и `HudConstructorWindow.cs`: добавлена кнопка `«ПРОДОЛЖИТЬ»` (`Btn Continue`) в главном меню над «В ПОЛЁТ», восстанавливающая сохранённый корпус и прогресс профиля (по аналогии со `StartMenuPresenter` из `Rogulike AI 1`).
  - `GameMenu.cs` и `PrototypeFlight.cs`: исправлено восстановление блокировки курсора при нажатии `«ПРОДОЛЖИТЬ»` в меню паузы (`CloseGameMenu`), добавлена кнопка `«ИНВЕНТАРЬ И МОДУЛИ»` в меню паузы.
- **Плавный автопилот и реалистичный полёт НПС**:
  - `ShipSimulation.cs` и `FlightAuthority.cs`: добавлены угловая инерция/торможение при повороте (`SteerHeadingSmooth` с `angularVelocity` и плавным креном), сглаженный вектор увода `smoothedSteerDir`, убран резкий сброс скорости на коротких отрезках маршрута.
  - `SpaceBody.cs`: добавлена память стороны облёта с гистерезисом (`ref sideMemory`) и плавная кривая SmoothStep в `SteerAroundObstacles` — корабли больше не дёргают руль влево-вправо при лобовом сближении с препятствием.
  - `DroneOrbit.cs`: добавлены угловое ускорение/демпинг, сглаживание смены манёвров и направления носа (`smoothedDesired`, `smoothedFacing`), плавный синусоидальный зигзаг и непрерывный обход игрока/напарника без рывков.
  - `PrototypeFlight.cs` и `PatrolPresentation.cs`: добавлена суб-тиковая интерполяция (`FixedUpdate` -> `LateUpdate` `tickAlpha`) позиций и поворотов для корабля игрока, камеры и всех НПС, устраняющая микро-подёргивания на 60–144 FPS.
- **Инвентарь, модули и лут (по образцу `Rogulike AI 1`)**:
  - `FlightEconomy.cs`: снятие и установка модулей и оружия (`Install`, `RemoveWeapon`, `RemoveModule`) теперь доступны **как в доке, так и в открытом космосе** (торговля и ремонт остаются на станции).
  - `CargoPanel.cs`: обновлены цвета редкости рамок ячеек и установленного снаряжения, подробные тултипы характеристик, живой расчёт бонусов к скорости/ускорению/щиту, установка и снятие в один клик в полёте.
  - `ControlHintsHud.cs` и `CrewOverview.cs`: добавлена кнопка `«МОДУЛИ [I]»` на HUD рядом с `«МЕНЮ»`, подсказка `[I] Модули` в нижней панели во всех режимах и компактная панель установленных модулей `«МОДУЛИ [I]»` (`ДВГ / УСК / СКР / ЩИТ`) с подсветкой активных систем рядом со слотами оружия.
  - `PilotProfile.cs`, `ShipCargo.cs` и `Item_*.asset`: новым пилотам выдаются стартовые модули в трюм, на ассетах модулей настроены редкость и бонусы, а уничтоженные НПС с шансом `35%` сбрасывают модули и вооружение в трюм.

## v0.3.4 — 2026-12-21
- **Зум в изометрии (`V`) и на карте сектора (`M`)**:
  - `PrototypeFlight.cs`: нормализован ввод колёсика мыши (`±1` в Input System и `±120` на Windows), зум работает плавно в `tacticalView` и `gunning` (`targetOrthoSize = 6..54`, проверено `23.0 -> 20.20`).
  - `SectorMap.cs` и `PrototypeFlight.cs`: добавлены зум колёсиком к курсору (`0.75x..4.50x`), панорамирование ПКМ/СКМ, сброс (`R`), маска вьюпорта `RectMask2D` и безопасный `Dispose()`.
- **Индикатор цели и упреждения (`Target Lock` / `Lead`)**:
  - `PrototypeFlight.cs`: кольцо выделения цели и маркеры упреждения теперь разворачиваются к активной камере и выставляются на реальную высоту цели `mob.Altitude` вместо плоского горизонтального кольца.
- **Честная регистрация попаданий**:
  - `PrototypeFlight.cs`, `FlightAuthority.cs`, `DroneCombat.cs`, `ProjectileView.cs`: уменьшен автозахват в ручном прицеле (`hitR 0.72..1.15`, `AimAssistRadius = 1.15`), в момент подлёта рельсотронных снарядов (ручных и авто) проверяется реальная близость к живой цели (`<= 2.15`) — пролетевшие мимо снаряды больше не наносят фантомный урон и не взрываются в пустоте.
- **3D-модели всех НПС и восстановление ссылок сцены**:
  - `TestDrone.prefab` заменён с кубов-заглушек на 3D-корабль `spaceship_4` с форсажем `EngineThruster_Orange`.
  - `PatrolPresentation.cs`: убран пропуск `i == 0` для второго корабля патруля (`Drone D-2` получает `spaceship_2` / Fox), добавлена нормализация масштаба всех `patrolShipVariants` по габаритам меша и убран лишний разворот `180°`.
  - `OpenSpace.unity` и `StarterCargo.asset`: восстановлены стабильные ссылки `PrototypeFlight.cargoConfig -> StarterCargo.asset` и `shipDefense -> ShipDefense.asset` (`ЩИТ 100 / 100`).
- **Облёт препятствий и ИИ НПС**:
  - `SpaceBody.cs`: добавлен расчёт облёта твёрдых тел (`SteerAroundObstacles`).
  - `ShipSimulation.cs` и `FlightAuthority.cs`: автопилот маршрута и орбиты/преследования теперь облетают станции, планеты и астероиды и не сбрасывают маршрут при лёгком касании.
  - `DroneOrbit.cs` и `SectorPatrols.cs`: НПС в патруле и бою облетают препятствия, держат дистанцию с напарником и игроком, уходят в отрыв при падении щита ниже `22%` и не проходят сквозь твёрдые тела.

## v0.3.3 — 2026-12-21
- **3D-модели орудий на кораблях и вылет снарядов из стволов**:
  - Созданы отдельные префабы орудий без коллайдеров с точками дульного среза `Muzzle`: [Weapon_Railgun_R.prefab](../SpaceMMO/Assets/Prefabs/Weapons/Weapon_Railgun_R.prefab), [Weapon_Railgun_L.prefab](../SpaceMMO/Assets/Prefabs/Weapons/Weapon_Railgun_L.prefab), [Weapon_Lance.prefab](../SpaceMMO/Assets/Prefabs/Weapons/Weapon_Lance.prefab), [Weapon_MissilePod.prefab](../SpaceMMO/Assets/Prefabs/Weapons/Weapon_MissilePod.prefab), а также [Projectile_Missile_EVE.prefab](../SpaceMMO/Assets/Prefabs/Weapons/Projectile_Missile_EVE.prefab).
  - Расширены `RailgunConfig` (`weaponPrefab`, `mirroredWeaponPrefab`, `projectileColor`, `projectileScale`), окно редактора `WeaponEditorWindow` и компонент `ShipExteriorLayout` (`weaponMounts`, `SyncWeapons`, `GetMuzzleWorld`, `GetMuzzleForward`, `AimWeapons` с ограниченным доведением стволов к цели).
  - Настроен стартовый обвес и узлы подвески на корпусах: **«Искра»** (4 слота: 2 крыльевых `Weapon_Railgun_L/R` + 2 бортовых тяжёлых `Weapon_Lance`), **«Шквал»** (4 пусковые установки `Weapon_MissilePod`), **«Корсар»** (создан `Configs/Ships/Корсар/Exterior.prefab` с 6 узлами под все 3 типа орудий).
  - В магазине верфи сцены `OpenSpace.unity` добавлен `Item_MissilePod` в `CargoConfig.offers`; в `PrototypeFlight` добавлена живая пересинхронизация 3D-орудий при изменении экипировки (`SyncEquippedWeaponsVisuals`), в `ShipShieldEffect` исключены `Weapon Mount` из расчёта границ щита.
- **Ракеты в стиле EVE Online**:
  - `ProjectileView` переведён на выпуск снарядов/ракет строго из `Muzzle` соответствующего ствола с дульной вспышкой и разделением цвета/толщины трассеров (`Рельсотрон М` — голубой, `«Пика»` — золотисто-белый `1.45x`).
  - В `PlaceEveMissile` / `EvaluateEveMissileSpine` реализованы пуск ракет по направлению пусковой по кубической Безье и мягкое спиральное закручивание в полёте (`~1.85–2.25` витка, затухание амплитуды у ствола и цели) с пулированными полупрозрачными альфа-инверсионными следами (`SmokePoolSize = 192`).
  - В PlayMode подтверждено отсутствие ошибок/предупреждений в консоли Unity (`consoleErrors: 0, consoleWarnings: 0`).

## v0.3.2 — 2026-12-21
- **Выстрелы «Искры» (трассировка снарядов рельсотронов)**:
  - `SpaceMMO/Assets/Scripts/Combat/ProjectileView.cs`: перемещён безусловный `continue;` внутрь ветки `if (isMissile && visible)` в `ProjectileView.Draw`, из-за которого при стрельбе из рельсотронов «Искры» (`!isMissile`) пропускалось обновление позиции/поворота пула `railShells` и снаряды оставались замороженными в нулевой точке позади корабля; в проверке по PlayMode подтверждён расчёт `turret=(-0.69, 1.30, 2.57)` -> `boltPos=(-0.64, 0.68, 6.07)` с продвижением к цели `boltPos=(-0.04, 0.41, 10.36)`.
  - `SpaceMMO/Assets/Configs/Ships/Искра/Hull.asset`: поле `hullModel` переназначено на `Assets/Configs/Ships/Искра/Exterior.prefab` (вместо `spaceship_1.prefab` без точек крепления), вернув на место `Turret Mount (0.00, 1.32, 0.85)` и `Gun View (0.00, 0.22, 1.65)`.
- **Главное меню (`Display 1 No cameras rendering`)**:
  - `SpaceMMO/Assets/Scripts/Flight/PrototypeFlight.cs`: добавлена лёгкая камера очистки `Menu Clear Camera` через `SetMenuClearCamera(bool active)` (`cullingMask = 0`, `clearFlags = SolidColor`, `depth = -100`, без HDR/MSAA/теней/URP Depth/Opaque текстур), включаемая в `OpenMainMenu()` и отключаемая в `BeginFlight()`. Убирает надпись `Display 1 No cameras rendering` без просадки FPS в главном меню (`mainMenuMs: 8.515`, `mainMenuFps: 117.4`, `consoleErrors: 0`).

## v0.3.1 — 2026-12-21
- **Исправление FPS в Главном меню, Ангаре и бою (30 FPS → 135–147 FPS)**:
  - `PrototypeFlight.OpenMainMenu()`: отключены фоновые камеры (`flightCamera`, `interiorCamera`, `windowCamera`) пока открыто Главное меню или Ангар.
  - `MainMenuUi.cs`, `HangarMenu.cs`, `ContactPreview.cs`: отключён ежекадровый URP-рендер превью-камер (`enabled = false`, `RenderShadows/Depth/Color/PostProcessing = Off`, ручной `camera.Render()` на `20–25 Гц` и при перетаскивании). Замер в Unity CLI: Главное меню `7.42 мс (134.8 FPS)`, тактический полёт с 3D-превью `6.79 мс (147.2 FPS)`.
- **Чёткие прямоугольные полосы Щит/Броня без капсульных обрезков**:
  - `PrototypeMinimap.cs`: сброшены округлые спрайты у `shipShield`/`shipArmor`, тёмный фон трека и корректные отступы текста — полосы ровно заполняют `100%` рамки.
- **Точная центровка кольца дальности, вылет снарядов из оружия и отступ карточек целей**:
  - `PrototypeFlight.cs`: вычислен локальный визуальный центр корпуса `shipVisualCenterLocal`, кольцо дальности и изометрическая камера центрируются ровно на визуальном центре корабля (`ringScreen: (0.50, 0.51)`, `shipVisScreen: (0.50, 0.51)`).
  - `ProjectileView.cs`: выстрелы игрока кэшируют точку вылета прямо от `turretMount` (`weaponMuzzleWorld`), а выстрелы НПС — от 3D-модели атакующего корабля (`patrols.Model(i)`).
  - `CrewOverview.cs`: верхний ряд захваченных целей опущен до `y = -64` (`maxCardTopY = 483 < 491`), верхнее кольцо цели больше не обрезается краем экрана.
  - Проверка Unity CLI (`recompile`, Play Mode, `console status`): `errors: 0, consoleErrors: 0, consoleWarnings: 0, compilationFailed: false`.

## v0.3.0 — 2026-12-21
- **Исправление NRE при выходе из Главного меню, переименование в `Ships` и «Точка спавна»**:
  - `PrototypeNetwork.cs`: инициализация `manager` в `Awake` и проверка `manager == null` в `StopSession` (убран `NullReferenceException` при выходе из Главного меню).
  - Папка `Assets/Configs/Hulls` перенесена в `Assets/Configs/Ships` (`ShipCatalogWindow.cs` обновлён).
  - `SectorWindow.cs`: в меню `+ Добавить объект` добавлена кнопка `Точка спавна (Вход)`.
- **Оптимизация FPS (−50% устранено), зум в изометрии и кольцо дальности**:
  - `ContactPreview.cs`: камера 3D-превью цели перенесена на изолированный слой `y = -1800` с `RenderTexture 384×256` (убрана двойная отрисовка сектора и 50% просадка FPS: `10.97 мс` без превью / `12.07 мс` с превью).
  - `PrototypeFlight.cs`, `ControlHintsHud.cs`: плавный зум колёсиком мыши в изометрии (`7..44`) и бирюзовое 3D-кольцо дальности оружия вокруг корабля (`rangeRingActive: true`).
- **EVE-панель состояния корабля, полоски из `Rogulike AI 1` и 4+4 цели по горизонту**:
  - `PrototypeMinimap.cs`: переработана панель `СОСТОЯНИЕ КОРАБЛЯ` по образцу `CombatHudPresenter` (`Rogulike AI 1`) — `17px` полосы **Щит** и **Броня** с анимацией белого следа урона, встроенными значениями (`92 / 100`), счётчиком груза/кредитов/опыта и круговым спидометром EVE.
  - `CrewOverview.cs`: захваченные цели выстроены по горизонту до **8 шт. (4 верхний ряд + 4 нижний ряд)** с уменьшенным масштабом (`0.64`); убрана лишняя кнопка в пользу компактного EVE-переключателя `AUTO`.
- **Видимые трассеры «Искры», оптимизация ракет EVE и эффекты попаданий**:
  - `ImpactVfx.cs`, `ProjectileView.cs`: яркие 3D-трассеры рельсотрона для «Искры» (`iskraBoltVisible: true`, `scale: (0.22, 0.22, 2.25)`), удалены тяжёлые `TrailRenderer` на ракетах (`trailCount: 0`) — заменены облегчёнными 3D-ракетами с факелом и пулом дыма (`36` сфер), добавлены пулированные вспышки/волны попаданий.
- **Авто-преследование и умный ИИ врагов (`Fox` + новые корабли)**:
  - `FlightAuthority.cs`: в режиме `AUTO` корабль автоматически сближается с врагом до дистанции поражения (`dist: 64.31 -> 60.55`, `autoChasedCloser: true`).
  - `DroneOrbit.cs`, `SectorPatrols.cs`, `PatrolPresentation.cs`: реакция на урон (`ReactToHit`), классы поведения (`Interceptor`, `Scout`, `Escort`, `Heavy`) с противоракетным зигзагом и фланговыми заходами; подключены `Fox` и новые НПС (`Raider`, `Viper`, `Bastion`) на разные модели кораблей.
  - Проверка Unity CLI (`recompile`, Play Mode, `console status`): `errors: 0, consoleErrors: 0, compilationFailed: false`.

## v0.2.1 — 2026-12-21
- **Исправление растянутого щита и сопел «Шквала»**:
  - `Assets/Configs/Hulls/Шквал/Exterior.prefab`: уменьшены сопла `Thruster_L`/`Thruster_R` (`scale: (0.45, 0.45, 0.92)`) до аккуратного размера.
  - `Assets/Scripts/VFX/ShipShieldEffect.cs`: при расчёте габаритов щита исключены факелы двигателей и турели (`IsIgnoredForShieldBounds`), ограничено удлинение по оси Z (проверено: `shieldScale (3.02, 2.34, 5.39)`, `ratioZtoX: 1.79`).
  - `Assets/Scripts/UI/ContactPreview.cs`: скрыты факелы двигателей в 3D-превью Ангара и Главного меню.
- **EVE-HUD и Ангар без наложений**:
  - `Assets/Scripts/UI/CrewOverview.cs`: убрана широкая кнопка `Space Залп`, заменена компактной кнопкой `AUTO` (`54×44`) справа от модулей `RG 1..4`.
  - `Assets/Scripts/UI/PrototypeMinimap.cs`: добавлены чёткие полосы щита и брони (`9px`) в рамках с тёмными треками в панели `СОСТОЯНИЕ КОРАБЛЯ`.
  - `Assets/Scripts/UI/HangarMenu.cs`: расширено окно ангара (`940×548`), кнопки `В МЕНЮ [Esc]` и `НА БОРТ [Enter]` выровнены внутри рамки, убраны переносы текста характеристик, показан итоговый щит корпуса.
  - `Assets/Scripts/UI/TargetPortrait.cs`: номера орудий (`1 2 3 4`) сдвинуты ниже подписи расстояния (`y = -63`).
- **3D-стрельба из прицела (`G`), честные попадания ракет и курсор на `Alt`**:
  - `Assets/Scripts/Flight/PrototypeFlight.cs`, `FlightAuthority.cs`, `DroneCombat.cs`, `ProjectileView.cs`: истинный 3D-луч прицеливания по хитбоксам и упреждению врагов на любой высоте, самонаведение визуальных ракет на живую цель и строго нулевой урон при промахе мимо (`missDidZeroDamage: true`, `directHitDamaged: true`: `95 -> 95 -> 53`).
  - `Assets/Scripts/Flight/PrototypeFlight.cs`, `ControlHintsHud.cs`: удержание `Alt` освобождает курсор в прицеле (`G`) и на мостике (`V`) для нажатия на `[МЕНЮ]` и кнопки HUD.
  - Проверка Unity CLI (`recompile`, Play Mode, `console status`): `errors: 0, consoleErrors: 0, consoleWarnings: 0, compilationFailed: false`.

## v0.2.0 — 2026-12-21
- **Структура проекта и импорт из `Rogulike AI 1`**:
  - Все 46 скриптов перенесены через `AssetDatabase.MoveAsset` по логическим подпапкам: `Assets/Scripts/{Core,Flight,Combat,VFX,Data,UI,UI/Constructor}`.
  - Импортированы звуки боя (`Assets/Audio/SFX/`: `sfx_heavy_rail.wav`, `sfx_heavy_torpedo.wav`, `sfx_swarm_missile.wav`, `sfx_pulse_storm.wav`, `ShutRealGun.wav`, `Missile Sound.mp3`, `tik.wav`) и `Assets/Textures/FX/MissileSmoke.png`; добавлен пул `CombatAudio`.
- **Видимые 3D-щиты в стиле EVE для всех кораблей**:
  - `Assets/Shaders/EnergyShield.shader`, `Assets/Scripts/VFX/ShipShieldEffect.cs`: гексагональная Френель-оболочка для игрока (голубая), союзников и патрульных врагов (оранжево-янтарная) с направленными ударными волнами при попаданиях и импульсом пробоя (`shieldCount: 20` в Play Mode).
- **Второй игровой корабль «Шквал» (ракетный корвет) и ракетная механика**:
  - `Assets/Configs/Hulls/Шквал/{Hull.asset, Exterior.prefab}`, `Assets/Configs/Items/{Item_MissilePod.asset, MissilePodConfig.asset}`, `Assets/Scripts/Combat/{RailgunConfig.cs, ProjectileView.cs}`: тяжелее в инерции и развороте, усиленная броня/щит (`240 / 140`), залпы по 3 ракеты с дуговой 3D-траекторией и шлейфами (`activeMissiles: 12` в залпе).
- **Турели на корпусах, вид от пушки (`G`), плавный крен НПС и оптимизация мостика**:
  - Смонтированы видимые 3D-турели и точки `Gun View` на `Искра/Exterior.prefab` и `Шквал/Exterior.prefab` — камера прицела больше не заслоняется кормой корабля (`gunCamPos: (0.00, 1.44, 2.32)`).
  - `PatrolPresentation.cs`: экспоненциальное сглаживание угловой скорости и подъёма (убран судорожный крен между тиками симуляции).
  - `NebulaCloud.shader` (быстрый однослойный аналитический шум) и `PrototypeFlight.OptimizeCockpitCameras` (отключены лишние `Depth/Color Texture`, `MSAA`, `HDR`, тени, пост-обработка).
- **Главное меню, сценовой HUD и конструктор UI**:
  - `MainMenuUi.cs`, `GameMenu.cs`, `HangarMenu.cs`: полноценное Главное меню с превью корабля, ангар с выбором `Искра` / `Шквал` и кнопка `В ГЛАВНОЕ МЕНЮ` в паузе.
  - `HudThemeConfig.cs`, `HudPanel.cs`, `HudButton.cs`, `Assets/Editor/HudConstructorWindow.cs` (`SpaceMMO/Конструктор HUD и Меню`), `Assets/Configs/UI/EveHudTheme.asset`: сценовой HUD в `OpenSpace.unity` без наложений (`previewAboveOverview: true`, `sightOverlap*: false`), 3D-превью цели перенесено наверх над списком `ОБЗОР`.
  - Проверка Unity CLI (`recompile`, Play Mode, `console status`): `errors: 0, consoleErrors: 0, compilationFailed: false`.

## v0.1.5 — 2026-12-21
- **Компактный EVE-интерфейс без наложений и адаптируемость под разрешения**:
  - `PrototypeFlight.cs`, `PrototypeMinimap.cs`, `CrewOverview.cs`, `ControlHintsHud.cs`, `ContactPreview.cs`, `TargetPortrait.cs`, `DockPanel.cs`: переработана компоновка HUD по референсу EVE — компактная миникарта в левом верхнем углу с кнопкой `[МЕНЮ]`, единая правая панель `ОБЗОР` с обрезаемым списком контактов и встроенным превью цели, выровненные карточки захваченных целей, единая панель `СОСТОЯНИЕ КОРАБЛЯ`, слоты `RG 1..4` + `Space Залп | G Прицел` и тонкая нижняя панель подсказок.
  - `CanvasScaler` переведён в `ScreenMatchMode.Expand`, добавлен расчёт минимальной физической толщины рамок и линий сетки миникарты (проверено визуально и по кадрам в `1280×720` и `989×513`).
- **3D-траектории снарядов по высоте**:
  - `DroneCombat.cs`, `FlightAuthority.cs`, `PrototypeNetwork.cs`, `ProjectileView.cs`, `PrototypeFlight.cs`: передача и сериализация `ShotEndY` / `aimY`, 3D-интерполяция и ориентация снарядов `Quaternion.LookRotation` (проверено в Play Mode: `shellActive: true`, `shellPitchX: 351.47°`).
- **Тактические манёвры НПС**:
  - `DroneOrbit.cs`, `PatrolPresentation.cs`: замена синусоидального полёта на тактические состояния (`Engage`, `StrafeLeft`, `StrafeRight`, `BreakOff`) с плавной сменой высоты и визуальным креном/тангажом (проверено: `minY: -1.30`, `maxY: +2.11`, `maxBank: 26°`, `maxPitch: 18°`).
- **Оптимизация FPS**:
  - `GameSettings.cs`, `SpaceSkybox.shader`, `PrototypeFlight.cs`, `PrototypeMinimap.cs`, `CrewOverview.cs`, `ControlHintsHud.cs`: убран лимит 60 FPS по умолчанию (`TargetFps = -1`), отключён `allowHDR` у интерьерной/оконной камер, `fbm` в шейдере неба сокращён до 2 октав, добавлено кэширование HUD-строк.
  - Проверка Unity CLI (`recompile`, Play Mode, `console status`): `errors: 0, consoleErrors: 0, compilationFailed: false`.

## v0.1.4 — 2026-12-21
- **Оптимизация FPS на мостике / в кокпите (`PrototypeFlight.cs`, `SpaceSkybox.shader`, `NebulaCloud.shader`)**:
  - На `interiorCamera` и `windowCamera` отключены лишние проходы теней и MSAA (`allowMSAA = false`, `renderShadows = false`), дальность отсечения `windowCamera` ограничена до `240–280 км`.
  - В `SpaceSkybox.shader` и `NebulaCloud.shader` число октав FBM-шума снижено с 4 до 3 (~35% быстрее на пиксель). Время кадра в кокпите теперь близко к виду от пушки (~54–59 FPS при лимите 60 FPS).
- **Исправление стрельбы в виде от оружия (`PrototypeFlight.cs`, `ProjectileView.cs`)**:
  - При входе в прицел (`SetSight(true)`) принудительно сбрасывается `cursorReleased = false`, а ЛКМ в `UpdateGunnerControls` теперь стреляет независимо от захвата курсора (`cursorCaptured` ограничивает только поворот камеры); плоскость луча привязана к высоте корабля `ship.position.y`.
- **Настройки VSync и лимита FPS (`GameSettings.cs`, `GameMenu.cs`, `PrototypeFlight.cs`)**:
  - Добавлен класс [GameSettings.cs](../SpaceMMO/Assets/Scripts/Core/GameSettings.cs) с сохранением в `PlayerPrefs` (`VSync` Вкл/Выкл, лимит `30 / 60 / 120 / 144 / Без лимита`) и применением в `PrototypeFlight.Awake()`.
- **Современный анимированный EVE-интерфейс (`EveUi.cs`, `GameMenu.cs`, `HangarMenu.cs`, `DockPanel.cs`, `CrewOverview.cs`, `ControlHintsHud.cs`)**:
  - Создан [EveUi.cs](../SpaceMMO/Assets/Scripts/UI/EveUi.cs): полупрозрачные тёмные панели с тонкими бирюзовыми рамками, шапки разделов, плавная анимация открытия (scale + alpha) и плавные анимации наведения/нажатия на всех кнопках меню и слотах HUD.
  - Переделаны меню паузы (`GameMenu`: две колонки с разделом `Настройки` и списком управления) и ангар (`HangarMenu`).
  - Табличка стыковки `Нажмите [B], чтобы войти в док` в `DockPanel` перенесена вниз экрана (`y = 74`), чтобы не перекрывать обзор в центре.
- **Более плавная и зрелищная физика корабля (`ShipSimulation.cs`)**:
  - `Inertia` увеличена с `0.15f` до `0.34f`, разгон сглажен (`acceleration * 0.82f`), визуальный крен смягчён (`Exp(-5.5 * dt)`).
- **Модульные префабы двигателей и эффект взрыва (`ThrusterGlow.shader`, `EngineThrusterEffect.cs`, `ExplosionEffect.cs`, `ShipExteriorLayout.cs`, `PatrolPresentation.cs`)**:
  - Создан шейдер [ThrusterGlow.shader](../SpaceMMO/Assets/Art/Shaders/ThrusterGlow.shader) и редактируемые префабы сопел `Assets/Prefabs/FX/EngineThruster_Blue.prefab` и `EngineThruster_Orange.prefab` (все детали и цвета пламени/частиц доступны в Инспекторе `EngineThrusterEffect`), подключены к `spaceship_1.prefab` и `Искра/Exterior.prefab`.
  - Создан префаб взрыва `Assets/Prefabs/FX/ShipExplosion.prefab` (`ExplosionEffect`), срабатывает при уничтожении дронов и респауне игрока.
- **Проверки**: `unity recompile` (`errors: 0, warnings: 0`), `console status` (`consoleErrors: 0, consoleWarnings: 0`), Play Mode (`cockpitFps = 54.0`, `sightFps = 59.4`, `cursorReleasedInSight = false`, `shotIdAfter = 1`, `shellVisible = true`, `thrusters = 2`), визуальная проверка `v014_pause.png` и `v014_hud_thrusters2.png`.
- **Бэкап**: `Backups/v0.1.4/`

## v0.1.3 — 2026-12-21
- **Освещение в духе EVE Online и звезда сектора (`StarCorona.shader`, `PrototypeFlight.cs`, `Aster.asset`)**:
  - Создан шейдер [StarCorona.shader](../SpaceMMO/Assets/Art/Shaders/StarCorona.shader), префаб `Star_Sun.prefab` и карточка [Star Sun/Object.asset](../SpaceMMO/Assets/Configs/SpaceObjects/Star%20Sun/Object.asset) (`type = Star`, `radius = 18`, `elevation = -10`), звезда размещена в [Aster.asset](../SpaceMMO/Assets/Configs/Sectors/Aster.asset) (`(-162, 92)`).
  - В `PrototypeFlight.ApplySector()` основной `Directional Light` автоматически разворачивается **от звезды сектора** под скользящим углом `14°` (терминатор день/ночь без блика «лампы» сверху), а с противоположной стороны добавлен холодный контровой свет `EVE Rim Light` (`0.52`, бирюзовый).
- **Свободный обзор вверх/вниз из кабины пилота (`ShipSimulation.cs`, `PrototypeFlight.cs`)**:
  - В `ShipSimulation.Step` убрано принудительное возвращение `Pitch` к `0` при остановке мыши в кабине — наклон взгляда вверх/вниз удерживается свободно в пределах `±pilotPitchLimit` (клавиша **`X`** мягко выравнивает нос). В изометрии после отпускания `Q`/`C` нос автоматически выравнивается.
- **Шары столкновения только для сферических тел и невидимые коллайдеры моделей (`SpaceObjectDefinition.cs`, `SpaceObjectWindow.cs`, `SpaceBody.cs`, `FlightAuthority.cs`, `PrototypeFlight.cs`)**:
  - Добавлен флаг `showCollisionSphere`: визуальный шар столкновения создаётся только для `Tinniuq` (`Planet`), а все астероиды и метеориты используют невидимые выпуклые `MeshCollider` формы модели (`TryResolveCollision` через `Collider.ClosestPoint`).
- **Сетка миникарты при любых разрешениях (`PrototypeMinimap.cs`)**:
  - Линии сетки переведены на якорные пропорции `1/6..5/6` с минимальной физической толщиной (`>= 1.6` физического пикселя, минимум `2f`) и добавлена рамка по периметру — сетка больше не пропадает при смене разрешения.
- **Интерфейс и контекстные подсказки (`ControlHintsHud.cs`, `CrewOverview.cs`, `PrototypeMinimap.cs`, `PrototypeFlight.cs`)**:
  - Добавлен `ControlHintsHud` в стиле `DockPanel`: контекстная табличка взаимодействия возле пультов (`Нажмите [E], чтобы занять штурвал / пульт орудий / мостик капитана`), нижняя панель горячих клавиш для текущего режима (ходьба, кабина, изометрия, прицел) и верхняя плашка телеметрии (`СКОРОСТЬ` и `ВЫСОТА`). Русифицированы строки в `CrewOverview` и `PrototypeMinimap`.
- **Проверки**: `unity recompile` (`errors: 0, warnings: 0`), `console status` (`consoleErrors: 0, consoleWarnings: 0`), Play Mode (`colSpheres = ["Tinniuq"]`, `astColliders = 1`, `astPushHit = true`, `pitchedAfterDown = pitchedAfterIdle = 39.0`, `sunRot = (14, 119.59, 0)`, `rimRot = (16, 274.59, 0)`, `gridCount = 14`), визуальная проверка скриншотов.
- **Бэкап**: `Backups/v0.1.3/`

## v0.1.2 — 2026-12-21
- **Исправление кручения по часовой стрелке при остановке в изометрии (`ShipSimulation.cs`)**:
  - При входе в `arrivalRadius` точка маршрута теперь сразу снимается (`PauseRoute()`), а не кружит вокруг неё на скорости; при развороте на близкую точку позади (`headingError > 45°`, `distance < 6 * arrivalRadius`) скорость снижается до разворота носа.
- **Небольшой 3D-коридор полёта по высоте (`±2.5 км`) для игрока и врагов (`ShipSimulation.cs`, `DroneOrbit.cs`, `SectorContacts.cs`, `SectorPatrols.cs`, `PatrolPresentation.cs`, `ProjectileView.cs`, `PrototypeNetwork.cs`, `PrototypeFlight.cs`)**:
  - Корабль игрока может слегка подниматься/опускаться по оси Y (`[-2.5, +2.5]` км) от тангажа в кабине и клавиш **`Q` (вверх) / `C` (вниз)** в изометрии и от первого лица. Камера изометрии остаётся на фиксированной высоте для заметного параллакса.
  - Вражеские патрули (`DroneOrbit`) плавно меняют высоту в диапазоне `±2.2 км`, состояние `Altitude` синхронизируется по сети в снимках `FlightSnapshot` и `MobState`.
- **Настоящие слои глубины по высоте Y (`SpaceObjectDefinition.cs`, `SpaceObjectWindow.cs`, `SectorDefinition.cs`, `SectorWindow.cs`, `PrototypeFlight.cs`)**:
  - Добавлено поле `elevation` («Слой по высоте Y, км») в карточку объекта и переопределение `overrideElevation` / `elevation` в редакторе секторов (`SectorWindow`).
  - В окне «Космические объекты» добавлены пресеты слоёв глубины (`Плоскость (0)`, `Ниже (-18)`, `Фон (-40)`, `Выше (+10)`).
  - Дальность отсечения `flightFarClip` увеличена минимум до `320`, чтобы нижние фоновые слои не обрезались.
- **Полупрозрачный «полный шар» атмосферы (`SpaceBody.cs`, `Tinniuq/Object.asset`)**:
  - Зона гравитации/атмосферы `Tinniuq` (`30 км`) настроена как еле прозрачный объёмный шар (`gravityColor.a = 0.11`), в который корабль ныряет и летит внутри него. Убрано принудительное усиление альфы жёлтых сфер коллизий у мелких астероидов.
- **Космос в духе EVE Online, туманности, астероиды и метеориты**:
  - Новые URP-шейдеры: [SpaceSkybox.shader](../SpaceMMO/Assets/Art/Shaders/SpaceSkybox.shader) (красочный процедурный скайбокс с бирюзово-янтарно-фиолетовой галактикой и двумя слоями звёзд) и [NebulaCloud.shader](../SpaceMMO/Assets/Art/Shaders/NebulaCloud.shader) (объёмные газовые туманности без жёстких границ).
  - В `PrototypeFlight.ApplySector()` настроено трёхтоновое космическое освещение `AmbientMode.Trilight` (бирюзовый верх, индиго-горизонт, тёплый фиолетовый низ) + яркий тёплый свет звезды в `Aster.asset`.
  - Созданы префабы в `Assets/Prefabs/Space/` (`Asteroids/`, `Meteorites/`, `Nebulae/`) и зарегистрированы как карточки в `Assets/Configs/SpaceObjects/` (доступны в меню «Космические объекты» и «Секторы → + Добавить объект»):
    - Астероиды: `Астероид (синий)`, `Астероид (красный)`, `Скопление астероидов (фон)` (`Y = -22`).
    - Метеориты: `Метеорит железный`, `Метеорит кристаллический`, `Метеорит (фон)` (`Y = -14`).
    - Туманности: `Туманность (голубая)` (`Y = -34`), `Туманность (янтарная)` (`Y = -44`), `Туманность (фиолетовая)` (`Y = -28`).
  - Размещены в секторе [Aster.asset](../SpaceMMO/Assets/Configs/Sectors/Aster.asset) (`18` точек, `Problem() == null`).
- **Проверки**: перекомпиляция без ошибок (`errors: 0, warnings: 0`), `consoleErrors: 0`, Play Mode проверка (16 `SpaceBody` на разных слоях Y `-44..0`, `climbedAlt = 2.5`, `divedAlt = -2.5`, `mobAlts` в `±2.2`), визуальная проверка `sector_overview.png` и `tinniuq_submerged.png`.
- **Бэкап**: `Backups/v0.1.2/`

## v0.1.1 — 2026-12-21
- **Инерция корабля (`ShipSimulation.cs`)**: уменьшена инерция по умолчанию (`Inertia = 0.15f`), торможение/реверс ускорены (`stopRate = braking / Inertia`), остановка с `8 км/с` теперь занимает ~0.14 с. Исправлена проекция мировой гравитации в локальные координаты корабля; добавлен метод `Collide` с поддержкой отскока (`collisionRestitution`) и гашения нормальной скорости.
- **Столкновения и масштаб тел (`PrototypeFlight.cs`, `FlightAuthority.cs`, `SpaceBody.cs`)**:
  - Исправлена регистрация `sectorBodies` в `BeginFlight()` после инициализации `world` (включая поддержку dedicated-сервера); ранее `ApplySector()` в `Awake()` вызывался при `world == null`.
  - Масштабирование модели теперь измеряет реальные границы префаба (`MeasureModelRadius`), чтобы `1 ед. = 1 км` для любых ассетов (в т.ч. `Tinniuq Planet.prefab` с радиусом меша `12.44`).
  - Исправлен двойной масштаб дочерних сфер в `SpaceBody` (компенсация `lossyScale` родителя) и радиус столкновения в `ResolveBodies` (`radius + 1.2f`).
- **Атмосфера и зоны в URP (`Atmosphere.shader`, `SpaceBody.cs`, `Tinniuq/Object.asset`)**:
  - Шейдер `SpaceMMO/Atmosphere` переведён на URP HLSL (`Core.hlsl`) с поддержкой ортографической/изометрической камеры (`GetWorldSpaceNormalizeViewDir`).
  - Заполнена середина атмосферы (`_InnerGlow`), добавлено мягкое затухание внешнего края (`_EdgeSoftness`) и объёмное свечение для зон гравитации и столкновения (золотая оболочка столкновения теперь видна вокруг поверхности).
  - В `Tinniuq/Object.asset` включены `physics: 1`, `backdrop: 0`, `layer: 0`, задан `radius: 12.5`.
- **Назначение слоя в редакторе (`SpaceObjectDefinition.cs`, `SpaceObjectWindow.cs`, `CrewOverview.cs`)**:
  - В `SpaceObjectDefinition` добавлено поле `layer`; в `SpaceObjectWindow` добавлены `LayerField` и кнопки `Назначить Default` / `Назначить Backdrop`.
  - `CrewOverview.Inspect` учитывает физический радиус объекта для клика по крупным планетам.
- **Проверки**: перекомпиляция без ошибок (`errors: 0, warnings: 0`), в Play Mode проверены `registeredBodiesCount = 1`, остановка за `0.14 с`, столкновение на дистанции `13.7 км` (`12.5 + 1.2`) и визуал в `Game` view.
- **Бэкап**: `Backups/v0.1.1/`

## v0.1.0 — 2026-12-21
- Базовая версия до правок (`ProjectSettings.asset`: `0.1.0`, коммит `b991d7e`).
