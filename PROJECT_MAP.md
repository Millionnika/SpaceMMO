# SpaceMMO · карта проекта

Открывайте в Unity [SpaceMMO](SpaceMMO/). Перед задачей прочитайте [правила](AGENTS.md) и раздел «Сейчас» в [ROADMAP](ROADMAP.md). Здесь ищите точку входа, в [GAME_DESIGN](Docs/GAME_DESIGN.md) — подробности механик, в [LOAD_TESTS](Docs/LOAD_TESTS.md) — результаты проверок.

## Хочу изменить…

Пути в этом разделе отсчитываются от [Assets/Scripts](SpaceMMO/Assets/Scripts/). В таблице приведены имена файлов C# без расширения. Сначала откройте файл по ссылке.

| Задача | Точка входа и связанные файлы |
|---|---|
| Начало полёта, порядок обновления, посты экипажа, переключение режимов | [Flight/PrototypeFlight](SpaceMMO/Assets/Scripts/Flight/PrototypeFlight.cs) связывает сцену, ввод, сеть и HUD |
| Клавиши, мышь, курсор | [Flight/FlightInput](SpaceMMO/Assets/Scripts/Flight/FlightInput.cs) формирует PilotCommand. Приоритет карты, меню и постов задаёт PrototypeFlight |
| Движение и высота | [Flight/ShipSimulation](SpaceMMO/Assets/Scripts/Flight/ShipSimulation.cs) рассчитывает движение. Сближение и орбита — Flight/ContactNavigation |
| Вид из окна, зум, прицел, фон | [Flight/FlightCameras](SpaceMMO/Assets/Scripts/Flight/FlightCameras.cs). Настройки Inspector и передача зума при прыжке остаются в PrototypeFlight |
| Корпус, мостик, двигатели и оружие | [Flight/ShipAssembly](SpaceMMO/Assets/Scripts/Flight/ShipAssembly.cs) собирает корабль. ShipExteriorLayout — крепления, турель, точки камеры. ShipInteriorLayout — пульты и места появления экипажа |
| Состояние корабля и команды | [Flight/FlightAuthority](SpaceMMO/Assets/Scripts/Flight/FlightAuthority.cs). Торговые операции того же класса — [Economy/FlightEconomy](SpaceMMO/Assets/Scripts/Economy/FlightEconomy.cs). Трюм и каталог Goods — Data/ShipCargo |
| Бой и визуал выстрела | [Combat/DroneCombat](SpaceMMO/Assets/Scripts/Combat/DroneCombat.cs), MobBattery. Отрисовка — ProjectileView, звук — CombatAudio, щиты и эффекты — VFX |
| Мобы и патрули | [World/SectorPatrols](SpaceMMO/Assets/Scripts/World/SectorPatrols.cs), SpawnPlan и SpawnWaves. Модели — Combat/PatrolPresentation, эффекты появления — Combat/ArrivalView |
| Секторы, переходы и сохранение мира | [World/SectorRegistry](SpaceMMO/Assets/Scripts/World/SectorRegistry.cs), SectorDefinition, SectorFleet. Сохранение — Persistence/WorldCheckpoint. Запрос прыжка — Network/PrototypeNetwork |
| Карта, миникарта, обзор целей | [World/SectorMap](SpaceMMO/Assets/Scripts/World/SectorMap.cs), UI/PrototypeMinimap, UI/CrewOverview и CrewOverview.Filters. Значки классов строит CrewOverview.Filters по ShipClassCatalog в Core/SpaceScaleCatalog.cs. Превью — UI/ContactPreview, портрет — UI/TargetPortrait |
| Главное меню, ангар, вход | [UI/MainMenuUi](SpaceMMO/Assets/Scripts/UI/MainMenuUi.cs), HangarMenu, ServerFields, SavedLogin. Меню в полёте — GameMenu |
| Трюм, док, HUD | [UI/CargoPanel](SpaceMMO/Assets/Scripts/UI/CargoPanel.cs), DockPanel, ControlHintsHud. [CrewOverview](SpaceMMO/Assets/Scripts/UI/CrewOverview.cs) кеширует подписи оружия и модулей, CrewOverview.Filters — расстояния до игроков и построек. Перетаскивание в доке обрабатывает CargoPanel. Команды InstallWeaponAt, RemoveWeaponAt и RemoveModuleAt проходят через PrototypeNetwork.Commands в FlightEconomy. ShipCargo.StoreOne проверяет ячейку трюма. Позиции генераторов локальны, сервер сохраняет количество по типам. Общие элементы — EveUi и UI/Constructor |
| Другие игроки, детализация | [Combat/FleetView](SpaceMMO/Assets/Scripts/Combat/FleetView.cs), ShipLod. Данные удалённых кораблей и выстрелов — Network/PrototypeNetwork |
| Масштаб, расстояния | [Core/SpaceUnits](SpaceMMO/Assets/Scripts/Core/SpaceUnits.cs) — [правила масштаба](Docs/GAME_DESIGN.md#единый-масштаб-объектов). Для размеров моделей см. Core/SpaceScaleCatalog, общая настройка классов и размеров — [ConstructionSizeField](SpaceMMO/Assets/Editor/Shared/ConstructionSizeField.cs). Для полей в км — Editor/Shared/SpaceUnitField |
| Нагрузочная проверка и маршрут | [Diagnostics/SectorBenchmark](SpaceMMO/Assets/Scripts/Diagnostics/SectorBenchmark.cs), SectorTravelCheck. Условия запуска сверяйте с LOAD_TESTS |

## Полёт и сеть по файлам

На объектах сцены остаются два компонента — PrototypeFlight и PrototypeNetwork. Файлы с суффиксами после точки содержат части этих классов (partial) и используют общее состояние. Остальные четыре класса в таблице самостоятельные. Новую независимую логику выносите в отдельный класс.

| Файл | Ответственность |
|---|---|
| [BridgeStations](SpaceMMO/Assets/Scripts/Flight/BridgeStations.cs) | Поиск ближайшего пульта, подсказка, запрос места и показ напарника |
| [SectorScene](SpaceMMO/Assets/Scripts/Flight/SectorScene.cs) | Построение сектора, освещение, модели и физические тела |
| [PrototypeFlight.Setup](SpaceMMO/Assets/Scripts/Flight/PrototypeFlight.Setup.cs) | Начало полёта, создание кораблей и симуляции сектора |
| [PrototypeFlight.Controls](SpaceMMO/Assets/Scripts/Flight/PrototypeFlight.Controls.cs) | Приоритет окон, выбор цели, прицел, навигация и огонь |
| [PrototypeFlight.Presentation](SpaceMMO/Assets/Scripts/Flight/PrototypeFlight.Presentation.cs) | Кадровое обновление моделей, эффектов и HUD |
| [GameTransport](SpaceMMO/Assets/Scripts/Network/GameTransport.cs) | Адреса, порты и настройки Unity Transport |
| [SnapshotCodec](SpaceMMO/Assets/Scripts/Network/SnapshotCodec.cs) | Подготовка снимка, видимые корабли и выстрелы, упаковка координат и здоровья |
| [PrototypeNetwork.Session](SpaceMMO/Assets/Scripts/Network/PrototypeNetwork.Session.cs) | Старт и остановка сеанса, допуск и отключение игроков |
| [PrototypeNetwork.Commands](SpaceMMO/Assets/Scripts/Network/PrototypeNetwork.Commands.cs) | Передача и выполнение команд, сообщения экипажа |
| [PrototypeNetwork.Snapshots](SpaceMMO/Assets/Scripts/Network/PrototypeNetwork.Snapshots.cs) | Порядок записи и чтения снимков, типы PeerShip и PeerShot |
| [PrototypeNetwork.Probe](SpaceMMO/Assets/Scripts/Network/PrototypeNetwork.Probe.cs) | Автоматическая клиентская проверка в Development Build |

### Сохранения и время жизни ресурсов

- [ProfileOutbox](SpaceMMO/Assets/Scripts/Persistence/ProfileOutbox.cs) — дисковая очередь подтверждений профиля. Порядок восстановления и конфликтов описан в [документации сервера](Docs/SERVER.md#восстановление-профилей).
- [SectorDefinition](SpaceMMO/Assets/Scripts/World/SectorDefinition.cs) — PersistentId для сети, профиля и снимка мира. Имя файла и title можно менять. Копии создавайте через «Сохранить копию» в окне секторов.
- [RuntimeMaterials](SpaceMMO/Assets/Scripts/VFX/RuntimeMaterials.cs) — материалы, созданные на время жизни объекта. Импортированные ассеты и общий материал щитов остаются вне этого владельца.

## Сцены

[Список сборки](SpaceMMO/ProjectSettings/EditorBuildSettings.asset) и [сборка из меню сервера](SpaceMMO/Assets/Editor/Server/ServerMenu.cs) различаются.

| Сцена | Назначение |
|---|---|
| [OpenSpace](SpaceMMO/Assets/Scenes/OpenSpace.unity) | Первая в списке. Игровая сцена. ServerMenu собирает только её |
| [SampleScene](SpaceMMO/Assets/Scenes/SampleScene.unity) | Вторая, тоже включена в Build Settings. Не используйте как точку входа сетевой игры |
| [ALL_SPACESHIPS](SpaceMMO/Assets/ThirdParty/FREE%20Low%20Poly%20Spaceships/Scene/ALL_SPACESHIPS.unity) | Демонстрация кораблей |
| [Floreswa / SampleScene](SpaceMMO/Assets/ThirdParty/Floreswa/Scene/SampleScene.unity) | Демо пакета, отличается от SampleScene в Scenes |
| [FreeSciFi](SpaceMMO/Assets/ThirdParty/FreeSciFi/Scenes/FreeSciFi.unity) | Демо пакета |
| [Projectile Factory Demo](SpaceMMO/Assets/ThirdParty/Magic%20Pig%20Games%20%28Infinity%20PBR%29/FORGE3D%20-%20Sci-Fi%20Effects/Scene/Projectile%20Factory%20Demo%20-%20FORGE3D%20-%20Sci-Fi%20Effects.unity) | Демонстрация эффектов |

Секторы Астер, Erior и Amber — карточки в [Configs/Sectors](SpaceMMO/Assets/Configs/Sectors/). Новый сектор создавайте в конструкторе. Отдельная сцена для него не требуется.

## Контент и конструкторы

[Как создавать и редактировать карточки](Docs/EDITORS.md)

Открывайте инструменты через меню **SpaceMMO**. Окна находятся в [Editor](SpaceMMO/Assets/Editor/), данные — в [Configs](SpaceMMO/Assets/Configs/). Файлы карточек имеют формат Unity ScriptableObject (`.asset`).

| Что | Окно | Путь относительно Configs и связи |
|---|---|---|
| Корабли | [ShipCatalogWindow](SpaceMMO/Assets/Editor/Catalogs/ShipCatalogWindow.cs) | `Ships/<имя>/Hull.asset` · HullDefinition → внешний префаб, интерьер, стартовые ItemDefinition |
| Оружие | [WeaponEditorWindow](SpaceMMO/Assets/Editor/Catalogs/WeaponEditorWindow.cs) | `Weapons/<имя>/Item.asset` → `Combat.asset` · ItemDefinition → Combat/RailgunConfig → звук и префабы |
| Предметы и модули | [ItemCatalogWindow](SpaceMMO/Assets/Editor/Catalogs/ItemCatalogWindow.cs) | `Items/<имя>/<имя>.asset` · ItemDefinition. Общий список ищет карточки во всём Configs |
| Мобы | [MobCatalogWindow](SpaceMMO/Assets/Editor/Catalogs/MobCatalogWindow.cs) | `Mobs/<имя>/<имя>.asset` · MobDefinition, настройки карточки — MobCardEditor |
| Космические объекты | [SpaceObjectWindow](SpaceMMO/Assets/Editor/Catalogs/SpaceObjectWindow.cs) | `SpaceObjects/<имя>/Object.asset` · SpaceObjectDefinition. Конкретное размещение хранит сектор |
| Секторы и врата | [SectorWindow](SpaceMMO/Assets/Editor/World/SectorWindow.cs) | `Sectors/*.asset` · World/SectorDefinition и SectorPoint. Дерево и фильтры — SectorWindow.Tree |
| Группы, маршруты, респаун | [SpawnWindow](SpaceMMO/Assets/Editor/World/SpawnWindow.cs) | `SectorDefinition.spawns` → SpawnPlan. Меняйте состав группы отдельно от карточки моба |
| Оформление HUD | [HudConstructorWindow](SpaceMMO/Assets/Editor/UI/HudConstructorWindow.cs) | `UI/EveHudTheme.asset` · UI/Constructor/HudThemeConfig |

Общий список карточек — [CatalogSidebar](SpaceMMO/Assets/Editor/Catalogs/CatalogSidebar.cs). Данные защиты — [Defense](SpaceMMO/Assets/Configs/Defense/), базовая экономика — [StarterCargo](SpaceMMO/Assets/Configs/Economy/StarterCargo.asset). Некоторые старые карточки имеют другие имена, например `Hull_Korsar.asset`. Проверяйте ссылку в Inspector и ID, сохраняйте существующие имена и GUID.

## Куда добавлять файлы

Пути ниже относительно [Assets](SpaceMMO/Assets/).

| Папка | Содержимое и формат |
|---|---|
| [Prefabs](SpaceMMO/Assets/Prefabs/) | Общие `.prefab` в Space, Weapons и FX. Уникальные префабы корпуса и интерьера могут лежать рядом с Hull.asset. Для собственного мостика нужен ShipInteriorLayout с captainConsole |
| [Audio/SFX](SpaceMMO/Assets/Audio/SFX/) | Эффекты `.wav` и `.mp3`. Звук выстрела назначается как AudioClip |
| [Art](SpaceMMO/Assets/Art/) | Materials — `.mat`, Shaders — `.shader`, Textures — `.png`, Meshes и Fonts — `.asset`. Для импортированных моделей есть примеры FBX в ThirdParty |
| [Configs/EquipmentIcons](SpaceMMO/Assets/Configs/EquipmentIcons/) | PNG иконок оборудования. Для полей Sprite выбирайте импорт Sprite (2D and UI) |
| [Resources](SpaceMMO/Assets/Resources/) | TargetDisc, TargetRing, TargetFallback. Перед сменой пути проверьте загрузку по строковому имени |
| [ThirdParty](SpaceMMO/Assets/ThirdParty/) | Скачанные наборы вместе с их зависимостями. Пакеты с обязательной структурой оставляйте на исходных путях |
| [Settings](SpaceMMO/Assets/Settings/) | Настройки Unity внутри Assets. Общие настройки проекта находятся уровнем выше в [ProjectSettings](SpaceMMO/ProjectSettings/) |

### Соглашения

- Для новых классов и методов используйте PascalCase, для полей и параметров — camelCase. Имя основного класса совпадает с файлом. Части класса называйте по задаче, например `CrewOverview.Filters.cs`. Основное пространство имён — `SpaceMMO`.
- Редакторский код храните в Editor, игровой — в Scripts по назначению. В Scenes кладите только сцены. Переносите ассеты вместе с `.meta` через Unity. Не меняйте выданные ID при правке названия.
- [TagManager](SpaceMMO/ProjectSettings/TagManager.asset) не определяет пользовательских тегов. Именованные слои — Default (0), TransparentFX (1), Ignore Raycast (2), Water (4), UI (5), BridgeInterior (8, мостик), Backdrop (9, фон). Используйте имена слоёв. При изменении масок проверьте обе камеры и прицел.
- Папки Library, Temp, Logs, Builds и выходные bin/obj генерируются локально. Исходники и конфигурацию там не храните.

## Клиент, сервер и зависимости

Сетевой протокол 34 задаёт PrototypeNetwork.Protocol. MainMenuUi показывает его рядом с Application.version. Editor/Server/ServerMenu.EnsurePlayer проверяет актуальность сборки перед запуском. [Инструкции по запуску](Docs/SERVER.md).

1. [ServerMenu](SpaceMMO/Assets/Editor/Server/ServerMenu.cs) запускает [Launcher.ps1](GameService/Launcher.ps1). Сценарии запуска и остановки — [GameService/README](Docs/SERVER.md).
2. При прямом интернет-подключении [PilotService](SpaceMMO/Assets/Scripts/Network/PilotService.cs) обращается к сервису аккаунтов по HTTPS, TCP 8443. [Program.cs](GameService/Program.cs) обрабатывает регистрацию, вход и операции с профилем. Хранилище — PostgreSQL.
3. [PrototypeNetwork](SpaceMMO/Assets/Scripts/Network/PrototypeNetwork.cs) управляет игровым соединением, командами и снимками состояния. Интернет-режим использует UDP 7777 с DTLS. Протокол 34. При изменении формата проверяйте чтение и запись на обеих сторонах.
4. [PilotProfile](SpaceMMO/Assets/Scripts/Persistence/PilotProfile.cs) восстанавливает данные пилота. [WorldCheckpoint](SpaceMMO/Assets/Scripts/Persistence/WorldCheckpoint.cs) снимает состояние мира на основном потоке. Сериализация и запись идут в фоне по одному снимку. На текущую и финальную запись при остановке выделено суммарно 15 секунд ожидания. При превышении лимита ищите в логе `world save timeout`, путь, версию и время секторов. [WorldCheckpoint.Storage](SpaceMMO/Assets/Scripts/Persistence/WorldCheckpoint.Storage.cs) проверяет контрольную сумму новых снимков, вызывает Flush(true) перед Move или Replace. При запуске более свежий целый .tmp имеет приоритет, при отсутствии или порче основного файла доступна .bak. Повреждённый оригинал при восстановлении сохраняется в .corrupt. Если файлы есть, но целых копий нет, сервер прерывает запуск. Сохраните все файлы для разбора. Для тестов сервера задавайте отдельный `SPACE_WORLD_FILE`.

| Среда | Источник версий |
|---|---|
| [Unity 6000.4.3f1](SpaceMMO/ProjectSettings/ProjectVersion.txt) | [manifest.json](SpaceMMO/Packages/manifest.json) · URP 17.4.0, Input System 1.19.0, uGUI 2.0.0, Netcode for GameObjects 2.13.3 |
| Unity Transport 2.7.2 | [packages-lock.json](SpaceMMO/Packages/packages-lock.json) · разрешённые версии зависимостей |
| ASP.NET Core, .NET 10, Npgsql 10.0.3 | [GameService.csproj](GameService/GameService.csproj) и [global.json](GameService/global.json) |

Обновляйте карту вместе с изменением путей, точек входа, связей, сцен или версий. Новые экземпляры контента по существующему шаблону перечислять поштучно не нужно.


### Статус сервера в меню «Онлайн»

MainMenuUi → ServerFields.CheckStatus → PilotService.IsOnline → PilotService.Probe (HTTPS, резервная попытка с системным прокси для приглашений) → GameService GET /status/{port}. Авторизованный выделенный сервер отправляет внутренний heartbeat раз в 2 с. При отсутствии сигнала 8 с статус устаревает. /health остаётся проверкой только сервиса аккаунтов. Проверка статуса не тестирует UDP-маршрут клиента.

### Вход на мостик

PrototypeFlight.WaitForShip закрывает управление и HUD до первого снимка. Ожидание соединения 20 с, после подключения ещё до 12 с на снимок. Esc возвращает в меню. PrototypeNetwork отправляет начальные снимки надёжно раз в 0,5 с до первого пакета экипажа. Обновлённый клиент отправляет его только после получения состояния корабля. При диагностике ищите First snapshot в логе клиента.

## Дополнительные точки входа

| Задача | Скрипты |
|---|---|
| Участники сектора и видимые корабли | [SectorFleet](SpaceMMO/Assets/Scripts/World/SectorFleet.cs) |
| Орудия мобов и визуал снарядов | [MobBattery](SpaceMMO/Assets/Scripts/Combat/MobBattery.cs), [ProjectileView](SpaceMMO/Assets/Scripts/Combat/ProjectileView.cs) |
| Мостик и внешний корпус | [ShipInteriorLayout](SpaceMMO/Assets/Scripts/Flight/ShipInteriorLayout.cs), [ShipExteriorLayout](SpaceMMO/Assets/Scripts/Flight/ShipExteriorLayout.cs) |
| ID экземпляров и привязка строк обзора | [SectorIdentity](SpaceMMO/Assets/Scripts/World/SectorIdentity.cs), [SectorContacts](SpaceMMO/Assets/Scripts/World/SectorContacts.cs) |
| Попадания, выбор оружия, щиты и броня | [DefenseConfig](SpaceMMO/Assets/Scripts/Data/DefenseConfig.cs) |
| Патрули, возрождение, погоня | [DroneOrbit](SpaceMMO/Assets/Scripts/Combat/DroneOrbit.cs) |
| Модели патрулей и фоновый трафик | [PatrolPresentation](SpaceMMO/Assets/Scripts/Combat/PatrolPresentation.cs), [SectorTraffic](SpaceMMO/Assets/Scripts/World/SectorTraffic.cs) |
| Цели, оружейная панель и предпросмотр | [ContactPreview](SpaceMMO/Assets/Scripts/UI/ContactPreview.cs) |
| Миникарта, карта и меню | [PrototypeMinimap](SpaceMMO/Assets/Scripts/UI/PrototypeMinimap.cs), [GameMenu](SpaceMMO/Assets/Scripts/UI/GameMenu.cs) |
| Трюм и торговля | [ShipCargo](SpaceMMO/Assets/Scripts/Data/ShipCargo.cs), [DockPanel](SpaceMMO/Assets/Scripts/UI/DockPanel.cs) |
