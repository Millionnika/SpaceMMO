using TMPro;
using UnityEngine;

namespace SpaceMMO
{
    public sealed class PrototypeMinimap : MonoBehaviour
    {
        [SerializeField] private RectTransform map;
        [SerializeField] private RectTransform shipMarker;
        [SerializeField] private RectTransform destinationMarker;
        [SerializeField] private RectTransform routeLine;
        [SerializeField] private TMP_Text controls;
        [SerializeField, Min(1f)] private float halfExtent = 42f;

        internal float HalfExtent => halfExtent;

        public void SetMapVisible(bool visible) => map.gameObject.SetActive(visible);

        public void SetControls(string message) => controls.text = message;

        public bool TryGetWorldPoint(Vector2 screenPoint, out Vector2 worldPoint)
        {
            worldPoint = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(map, screenPoint, null, out Vector2 point)
                || !map.rect.Contains(point))
                return false;

            worldPoint = 2f * halfExtent * (point / map.rect.size);
            return true;
        }

        public void ShowRoute(Vector2 position, Vector2? destination)
        {
            shipMarker.anchoredPosition = ToMapPoint(position);
            bool visible = destination.HasValue;
            destinationMarker.gameObject.SetActive(visible);
            routeLine.gameObject.SetActive(visible);
            if (!visible)
                return;

            destinationMarker.anchoredPosition = ToMapPoint(destination.Value);
            Vector2 start = shipMarker.anchoredPosition;
            Vector2 offset = destinationMarker.anchoredPosition - start;
            routeLine.anchoredPosition = start + offset * 0.5f;
            routeLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, offset.magnitude);
            routeLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
        }

        private Vector2 ToMapPoint(Vector2 point) => new Vector2(
            Mathf.Clamp(point.x / halfExtent, -1f, 1f) * (map.rect.width * 0.5f),
            Mathf.Clamp(point.y / halfExtent, -1f, 1f) * (map.rect.height * 0.5f));
    }
}
