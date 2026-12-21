using UnityEngine;

namespace SpaceMMO
{
    [DisallowMultipleComponent]
    public sealed class ShipExteriorLayout : MonoBehaviour
    {
        [Tooltip("Точка на корпусе, соответствующая Bridge Origin в интерьере. Синяя ось Z смотрит вперёд.")]
        public Transform bridgeAnchor;
        [Tooltip("Положение камеры ручной пушки. Если пусто, используется стандартная позиция «Искры».")]
        public Transform gunView;
        [Tooltip("Модули двигателей корабля с эффектом тяги.")]
        public EngineThrusterEffect[] thrusters;
    }
}
