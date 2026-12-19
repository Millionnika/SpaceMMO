# SpaceMMO · Путеводитель

**[Текущий этап и план](ROADMAP.md)** · [Правила для агентов](AGENTS.md) · [Игровая сцена](Assets/Scenes/OpenSpace.unity)

Космическая аркада с одиночным режимом и сетевым прототипом совместного управления кораблём. Один игрок может летать и сражаться с капитанского пульта. Второй может занять отдельный пост. Постоянного MMO-сервера пока нет.

## Как запустить

1. В Unity Hub выберите `D:\Unity Work\SpaceMMO\SpaceMMO` — папку с `Assets`, `Packages` и `ProjectSettings`. Версия редактора — **6000.4.3f1**, графика — URP.
2. Откройте **Assets → Scenes → OpenSpace** и нажмите Play. В Hierarchy объект **Flight Prototype** связывает сцену, корабль, интерфейс и симуляцию.
3. В ангаре выберите корабль стрелками или мышью, нажмите **На борт** или **Enter**. Подойдите к капитанскому пульту и нажмите **E**. Для проверки боя выберите в обзоре **«Дрон Тест в.1»**, затем нажмите **Пробел**. Нейтральный дрон отвечает после попадания.

| Действие | Управление |
|---|---|
| Занять или покинуть пост | E |
| Вид из окна или тактический вид у капитана | V |
| Курс в тактическом виде | ЛКМ по пустому месту, удержание для следования за курсором |
| Карта сектора и маршрут | M, ЛКМ по карте или миникарте, Shift + ЛКМ добавляет точку |
| Цели и стрельба | Tab — перебор целей, Пробел — автоогонь, G — прицел при доступе к оружию |
| Радиус орбиты | 1, 2, 3 при выбранной цели |
| Инвентарь, курсор, меню | I, Enter, Esc |
| Сетевая проверка | Esc → Мультиплеер. Хост и клиент должны быть собраны из одной версии проекта |

## Где редактировать контент

В верхнем меню Unity откройте **SpaceMMO**. В каждом каталоге есть поиск и кнопка **«Скопировать»**. Копия открывается как черновик. Задайте имя и нажмите «Создать» для записи в новую папку. Модели, иконки и ссылки на другие предметы могут оставаться общими. У копии оружия свой набор боевых параметров.

| Меню | Данные | Редактор |
|---|---|---|
| Корабли | [Hulls](Assets/Configs/Hulls/) · [HullDefinition](Assets/Scripts/HullDefinition.cs) | [ShipCatalogWindow](Assets/Editor/ShipCatalogWindow.cs) |
| Оружие | [Weapons](Assets/Configs/Weapons/) · [RailgunConfig](Assets/Scripts/RailgunConfig.cs) и карточка предмета | [WeaponEditorWindow](Assets/Editor/WeaponEditorWindow.cs) |
| Предметы | [Items](Assets/Configs/Items/) · [ItemDefinition](Assets/Scripts/ItemDefinition.cs) | [ItemCatalogWindow](Assets/Editor/ItemCatalogWindow.cs) |
| Мобы | [Mobs](Assets/Configs/Mobs/) · [MobDefinition](Assets/Scripts/MobDefinition.cs) | [MobCatalogWindow](Assets/Editor/MobCatalogWindow.cs) и [MobCardEditor](Assets/Editor/MobCardEditor.cs) |

Общий поиск и копирование — [CatalogSidebar](Assets/Editor/CatalogSidebar.cs). Некоторые старые настройки лежат в [Assets/Scenes](Assets/Scenes/), включая `StarterCargo.asset`, `DroneGun.asset` и `MediumRailgun.asset`. Проверяйте фактические ссылки в Inspector.

**Создание карточки моба само по себе не размещает его в секторе.** Тестовый дрон подключён на объекте Flight Prototype через поля `Starting Mob` и `Starting Mob Point`. Второе поле указывает на центр патруля. Изменение этой ссылки затронет первый контакт стартовой группы.

## Ангар и сетевой сектор

В **Flight Prototype → Owned Hulls** укажите доступные корпуса. Сейчас список общий для всех, «Искра» с четырьмя и «Корсар» с шестью пушками. Порядок корпусов должен совпадать у всех участников. Входом управляет [HangarMenu](Assets/Scripts/HangarMenu.cs). OpenSpace загружается первой в сборке.

Через **Esc → Мультиплеер** запустите хост или подключитесь на своём корабле. Для **Войти в экипаж** выберите при старте тот же корпус, что у хоста. На выделенном сервере выбирается первый совместимый экипаж со свободным постом. До сохранений при повторном входе на своём корабле выдаётся новый экземпляр.

Выделенный процесс запускается командой `./SpaceMMO.exe -batchmode -nographics -spaceServer -logFile server.txt`. Сетевой адрес по умолчанию 127.0.0.1:7777. [Примеры запуска и замеры](LOAD_TESTS.md).

## Где искать игровую логику

Основной путь команды — ввод в [PrototypeFlight](Assets/Scripts/PrototypeFlight.cs) → [PrototypeNetwork](Assets/Scripts/PrototypeNetwork.cs) → [FlightAuthority](Assets/Scripts/FlightAuthority.cs) → состояние `FlightSnapshot` → модели и интерфейс. В одиночной игре расчёты выполняются локально, в сетевой — на хосте или выделенном сервере. Сетевой слой использует Netcode for GameObjects.

| Что меняем | С чего начать в Assets/Scripts |
|---|---|
| Участники сектора и видимые корабли | [SectorFleet](Assets/Scripts/SectorFleet.cs), [FleetView](Assets/Scripts/FleetView.cs) |
| Орудия мобов и визуал снарядов | [MobBattery](Assets/Scripts/MobBattery.cs), [ProjectileView](Assets/Scripts/ProjectileView.cs) |
| Пульты, ввод, камеры, запуск | [PrototypeFlight](Assets/Scripts/PrototypeFlight.cs) |
| Полёт и маршрут до 16 точек | [ShipSimulation](Assets/Scripts/ShipSimulation.cs) |
| Мостик и внешний корпус | [ShipInteriorLayout](Assets/Scripts/ShipInteriorLayout.cs), [ShipExteriorLayout](Assets/Scripts/ShipExteriorLayout.cs) |
| Посты экипажа, права, назначение целей и награды | [FlightAuthority](Assets/Scripts/FlightAuthority.cs) |
| ID экземпляров и привязка строк обзора | [SectorIdentity](Assets/Scripts/SectorIdentity.cs), [SectorContacts](Assets/Scripts/SectorContacts.cs), реестр живых мобов в [SectorPatrols](Assets/Scripts/SectorPatrols.cs) |
| Попадания, выбор оружия, щиты и броня | [DroneCombat](Assets/Scripts/DroneCombat.cs), [DefenseConfig](Assets/Scripts/DefenseConfig.cs) |
| Патрули, возрождение, погоня | [SectorPatrols](Assets/Scripts/SectorPatrols.cs), [DroneOrbit](Assets/Scripts/DroneOrbit.cs) |
| Модели патрулей и фоновый трафик | [PatrolPresentation](Assets/Scripts/PatrolPresentation.cs), [SectorTraffic](Assets/Scripts/SectorTraffic.cs) |
| Цели, оружейная панель и предпросмотр | [CrewOverview](Assets/Scripts/CrewOverview.cs), [ContactPreview](Assets/Scripts/ContactPreview.cs) |
| Миникарта, карта и меню | [PrototypeMinimap](Assets/Scripts/PrototypeMinimap.cs), [SectorMap](Assets/Scripts/SectorMap.cs), [GameMenu](Assets/Scripts/GameMenu.cs) |
| Трюм и торговля | [CargoConfig и ShipCargo](Assets/Scripts/CargoConfig.cs), [CargoPanel](Assets/Scripts/CargoPanel.cs), [ItemStack](Assets/Scripts/ItemStack.cs) |

ID карточки в каталоге обозначает тип. Хост выдаёт каждому экземпляру числовой ID в рамках симуляции. Ноль означает отсутствие цели. После возрождения у корабля или моба новый ID, после повторного подключения у гостя тоже новый ID. Для сохранений потребуются отдельные постоянные идентификаторы. Строки обзора переводятся в ID через `SectorContactsView`. В сети выбор цели передаётся как `uint`.

Корабли перемещаются в плоскости X–Z. Крен и наклон носа визуальные. Мостик расположен отдельно от летящей модели. При работе с камерой проверяйте вид из окна и тактический вид.

При изменении сетевых данных сверяйте `FlightSnapshot`, заполнение снимка, запись, чтение, `WriteSnapshot`, `ReadSnapshot` и версию протокола в `PrototypeNetwork`. Проверяйте хост и отдельный клиент. Текущие ограничения и результаты проверок указаны в [плане](ROADMAP.md).
