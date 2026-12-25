using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Hull")]
    public sealed class HullDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Уникальный код корабля для сохранений. У нового корабля создаётся автоматически.")]
        public string id;
        [Tooltip("Имя корабля в интерфейсе. При создании используется и для имени папки.")]
        public string displayName;
        [Tooltip("Название класса для игрока. Например, лёгкий истребитель.")]
        public string shipClass;
        [Tooltip("Краткое описание корабля для карточки и будущей витрины верфи.")]
        [TextArea] public string description;
        [Tooltip("Внешний префаб корабля из Project. Используется в космосе и в 3D-превью. Нос направь вдоль оси +Z. Добавь ShipExteriorLayout для точки мостика.")]
        public GameObject hullModel;
        [Tooltip("Префаб комнат с коллизиями и оконным проёмом из Project. На корне нужен ShipInteriorLayout с назначенным пультом капитана.")]
        public GameObject interiorPrefab;
        [Tooltip("Необязательная 2D-картинка корабля в формате Sprite. Можно использовать для витрины верфи или карточки корабля.")]
        public Sprite portrait;
        [Tooltip("Карточки стартового оружия по порядку слотов. Пустая ячейка оставляет слот свободным. Пустой список использует оснащение сцены.")]
        public ItemDefinition[] startingWeapons = System.Array.Empty<ItemDefinition>();
        [Tooltip("Цена покупки в кредитах. Используется как данные для будущей продажи кораблей.")]
        [Min(0)] public int price;
        [Header("Масштаб")]
        [Tooltip("Игровой класс размера. Радиус корпуса задаётся в единицах Unity и используется для сравнения моделей.")]
        public SpaceScaleClass scaleClass = SpaceScaleClass.Fighter;
        [Tooltip("Радиус модели корпуса в единицах Unity (100 м). 0 — оставить размер префаба без изменений.")]
        [Min(0)] public float visualRadius = 1.5f;
        [Header("Flight")]
        [Tooltip("Максимальная скорость корпуса без модулей, в ед./с.")]
        [Min(0.1f)] public float maxSpeed = 8f;
        [Tooltip("Как быстро корабль набирает скорость, в ед./с².")]
        [Min(0.1f)] public float acceleration = 5f;
        [Tooltip("Как быстро корабль тормозит, в ед./с².")]
        [Min(0.1f)] public float braking = 9f;
        [Tooltip("Как быстро корабль поворачивает влево и вправо, в градусах в секунду.")]
        [Min(0.1f)] public float turnRate = 130f;
        [Tooltip("На каком расстоянии от точки маршрута корабль считает её достигнутой, в единицах Unity (100 м).")]
        [Min(0.05f)] public float arrivalRadius = 0.6f;
        [Header("Pilot view")]
        [Tooltip("Предельный наклон носа при ручном управлении из кабины, в градусах.")]
        [Range(0f, 45f)] public float pilotPitchLimit = 45f;
        [Tooltip("Максимальный визуальный крен корпуса на повороте, в градусах.")]
        [Range(0f, 30f)] public float pilotBank = 12f;
        [Header("Defense")]
        [Tooltip("Максимальная прочность брони корпуса.")]
        [Min(1)] public int armor = 150;
        [Tooltip("Ёмкость щита самого корпуса до бонусов оснащения.")]
        [Min(0)] public int shield;
        [Header("Slots")]
        [Tooltip("Количество оружейных слотов в инвентаре. В текущем боевом прототипе работают первые четыре.")]
        [Min(0)] public int weaponSlots = 4;
        [Tooltip("Общее число мест под генераторы скорости и щита.")]
        [Min(0)] public int generalSlots = 6;
        [Tooltip("Количество отсеков под специальное оборудование.")]
        [Min(0)] public int specialSlots = 2;
        [Tooltip("Количество слотов ракетомётов. Пока отображаются в инвентаре.")]
        [Min(0)] public int missileSlots = 1;
        [Tooltip("Количество отсеков под будущие модули улучшения.")]
        [Min(0)] public int upgradeSlots = 1;
        [Tooltip("Заявленное количество ручных турелей. Несколько турелей на корабле пока не подключены.")]
        [Min(0)] public int controlledTurrets;
        [Tooltip("Лимит целей корпуса для будущей системы захвата. Нынешний обзор работает с двумя целями патруля.")]
        [Min(0)] public int maxLockedTargets = 3;
        [Header("Cargo and crew")]
        [Tooltip("Максимальное количество единиц груза в трюме.")]
        [Min(0)] public int cargoCapacity = 400;
        [Tooltip("Расчётное число членов экипажа для карточки. Прототип поддерживает двух игроков на общем корабле.")]
        [Min(1)] public int crewCapacity = 1;
    }
}
