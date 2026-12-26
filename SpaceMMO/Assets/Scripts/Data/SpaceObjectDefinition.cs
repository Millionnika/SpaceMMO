using UnityEngine;

namespace SpaceMMO
{
    public enum SpaceObjectType { Station, Shipyard, Turret, Asteroid, Planet, Star, Mine, Colony, Gate, Beacon, Decoration, Custom }
    public enum Allegiance { Civilian, Pirate, Neutral }

    [CreateAssetMenu(menuName = "SpaceMMO/Space Object")]
    public sealed class SpaceObjectDefinition : ScriptableObject
    {
        public string id, displayName;
        [TextArea] public string description;
        public SpaceObjectType type;
        public Allegiance faction;
        public string customType;
        public GameObject prefab;
        [Header("Масштаб")]
        [Tooltip("Класс размера помогает выдерживать пропорции кораблей, станций и планет.")]
        public SpaceScaleClass scaleClass = SpaceScaleClass.Asteroid;
        [Tooltip("Радиус тела в единицах Unity (100 м). Заполняется вручную или кнопкой Apply Recommended Scale.")]
        [HideInInspector] public float recommendedRadius;
        public Sprite icon;
        [Min(.1f)] public float selectionRadius = 3;
        public bool showOnMap = true;

        [Header("Физика")]
        [Tooltip("Радиус тела в единицах Unity. Масштабирует модель (1 ед = 100 м) и задаёт размер столкновения. 0 — тело без физики.")]
        [Min(0)] public float radius = SpaceScaleCatalog.Radius(SpaceScaleClass.Asteroid);
        [Tooltip("Включить столкновения: корабль упрётся в тело и не пролетит сквозь него.")]
        public bool physics;
        [Tooltip("Тело станет триггером: физика Unity пропустит корабль, останется только симуляционная проверка.")]
        public bool isTrigger;
        [Tooltip("Упругость отскока: 0 — корабль мягко остановится у поверхности, 1 — отскочит как от резинки.")]
        [Range(0,1)] public float collisionRestitution = .3f;
        [Tooltip("Показывать визуальный полупрозрачный шар столкновения (нужно для планет и сферических тел). У остальных объектов используется невидимый коллайдер формы модели.")]
        public bool showCollisionSphere;

        [Header("Вращение")]
        [Tooltip("Скорость вращения вокруг оси, градусов в секунду. 0 — тело неподвижно.")]
        [Min(0)] public float spinSpeed;
        [Tooltip("Ось вращения модели. Обычно Y (вертикаль) или X/Z для астероидов.")]
        public Vector3 spinAxis = Vector3.up;
        [Tooltip("Начальный поворот модели, градусов. Позволяет разнородить одинаковые тела.")]
        [Min(0)] public float spinPhase;

        [Header("Гравитация")]
        [Tooltip("Включить зону притяжения: корабль будет тянуть к телу, пока он внутри зоны действия.")]
        public bool gravity;
        [Tooltip("Сила притяжения у поверхности тела (ед./с²). Больше — сильнее рывок к планете.")]
        [Min(0)] public float gravityStrength = 4;
        [Tooltip("Радиус зоны гравитации, ед. Unity. За пределами зоны тело не тянет корабль.")]
        [Min(0)] public float gravityRadius = 30;
        [Tooltip("Как быстро сила падает с расстоянием: 2 — по закону обратных квадратов (как в реальности), больше — быстрее.")]
        [Min(0)] public float gravityFalloff = 2;
        [Tooltip("Потолок ускорения: ограничивает максимальный рывок, который гравитация может сообщить кораблю.")]
        [Min(0)] public float gravityMaxAccel = 8;
        [Tooltip("Сглаживание в центре: убирает бесконечный рост силы при подлёте вплотную к телу.")]
        [Min(0)] public float gravitySoftening = 2;
        [Tooltip("Цвет и прозрачность шара зоны гравитации. Альфа — прозрачность (0 — полностью прозрачный).")]
        public Color gravityColor = new Color(.3f, .6f, 1f, .12f);

        [Header("Слои фона и высоты")]
        [Tooltip("Грубина космоса: тело видно в тактическом виде, но корабль проходит сквозь него, и выбрать его целью нельзя.")]
        public bool backdrop;
        [Tooltip("Слой по высоте Y (в единицах Unity): 0 — плоскость кораблей, < 0 — ниже плоскости (глубина), > 0 — выше плоскости.")]
        public float elevation;
        [Tooltip("Игровой слой (Unity Layer) объекта в рантайме. При включённом «Слой фона» автоматически используется Backdrop.")]
        public int layer;
        [Tooltip("Цвет и прозрачность шара столкновений. Альфа — прозрачность: 0 — невидимый, меньше — еле заметный.")]
        public Color collisionColor = new Color(1f, .8f, .2f, .08f);
        [ContextMenu("Apply Recommended Scale")]
        private void ApplyRecommendedScale() { recommendedRadius = SpaceScaleCatalog.Radius(scaleClass); radius = recommendedRadius; }
        public bool CanDock => type is SpaceObjectType.Station or SpaceObjectType.Shipyard;
        public bool Protected => CanDock && faction != Allegiance.Pirate;
    }
}
