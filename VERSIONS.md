# Журнал версий SpaceMMO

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
