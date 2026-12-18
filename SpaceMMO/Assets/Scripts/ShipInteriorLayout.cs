using UnityEngine;

namespace SpaceMMO
{
    [DisallowMultipleComponent]
    public sealed class ShipInteriorLayout : MonoBehaviour
    {
        [Tooltip("Начало координат мостика. Совместится с точкой Bridge Anchor на внешнем корпусе. Если пусто, используется корень префаба.")]
        public Transform bridgeOrigin;
        [Tooltip("Точка у пола, где появляется первый член экипажа. Синяя ось Z указывает направление взгляда.")]
        public Transform playerSpawn;
        [Tooltip("Точка появления второго игрока. Если пусто, используется Player Spawn.")]
        public Transform guestSpawn;
        [Tooltip("Точка, рядом с которой клавиша E открывает пульт капитана. Обязательна для интерьера.")]
        public Transform captainConsole;
        [Tooltip("Точка взаимодействия с пультом пилота. Оставь пустой, если отдельного пилота нет.")]
        public Transform pilotConsole;
        [Tooltip("Точка взаимодействия с пультом оружейника. Оставь пустой, если отдельного оружейника нет.")]
        public Transform gunnerConsole;
        [Tooltip("Положение и поворот камеры пилота. Если пусто, используется стандартная позиция «Искры».")]
        public Transform pilotView;
    }
}
