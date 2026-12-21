# Журнал версий SpaceMMO

## v0.1.3 — 2026-12-21
- **Освещение в духе EVE Online и звезда сектора (`StarCorona.shader`, `PrototypeFlight.cs`, `Aster.asset`)**:
  - Создан шейдер [StarCorona.shader](SpaceMMO/Assets/Shaders/StarCorona.shader), префаб `Star_Sun.prefab` и карточка [Star Sun/Object.asset](SpaceMMO/Assets/Configs/SpaceObjects/Star%20Sun/Object.asset) (`type = Star`, `radius = 18`, `elevation = -10`), звезда размещена в [Aster.asset](SpaceMMO/Assets/Configs/Sectors/Aster.asset) (`(-162, 92)`).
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
  - Новые URP-шейдеры: [SpaceSkybox.shader](SpaceMMO/Assets/Shaders/SpaceSkybox.shader) (красочный процедурный скайбокс с бирюзово-янтарно-фиолетовой галактикой и двумя слоями звёзд) и [NebulaCloud.shader](SpaceMMO/Assets/Shaders/NebulaCloud.shader) (объёмные газовые туманности без жёстких границ).
  - В `PrototypeFlight.ApplySector()` настроено трёхтоновое космическое освещение `AmbientMode.Trilight` (бирюзовый верх, индиго-горизонт, тёплый фиолетовый низ) + яркий тёплый свет звезды в `Aster.asset`.
  - Созданы префабы в `Assets/Prefabs/Space/` (`Asteroids/`, `Meteorites/`, `Nebulae/`) и зарегистрированы как карточки в `Assets/Configs/SpaceObjects/` (доступны в меню «Космические объекты» и «Секторы → + Добавить объект»):
    - Астероиды: `Астероид (синий)`, `Астероид (красный)`, `Скопление астероидов (фон)` (`Y = -22`).
    - Метеориты: `Метеорит железный`, `Метеорит кристаллический`, `Метеорит (фон)` (`Y = -14`).
    - Туманности: `Туманность (голубая)` (`Y = -34`), `Туманность (янтарная)` (`Y = -44`), `Туманность (фиолетовая)` (`Y = -28`).
  - Размещены в секторе [Aster.asset](SpaceMMO/Assets/Configs/Sectors/Aster.asset) (`18` точек, `Problem() == null`).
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
