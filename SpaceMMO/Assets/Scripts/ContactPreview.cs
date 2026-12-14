using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceMMO
{
    public sealed class ContactPreview : MonoBehaviour
    {
        public RawImage screen;
        public RectTransform eye;
        public RectTransform panel;
        [SerializeField, Range(3f, 16f)] private float initialDistance = 6f;
        private float yaw, elevation, distance, desiredDistance;
        private Vector3 previousPosition;
        private float speed, shotUntil;
        private int lastSequence, shownSpeed = -1;
        private bool showingShot;
        private TMP_Text status;
        private Camera view;
        private RenderTexture texture;
        private byte current;
        private bool expanded;
        internal bool Expanded => expanded && panel.gameObject.activeInHierarchy;
        private bool dragging;

        public bool Contains(Vector2 cursor) => panel.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(panel, cursor);

        private void Initialize(TMP_FontAsset font)
        {
            texture = new RenderTexture(640, 400, 24);
            screen.texture = texture;
            view = new GameObject("Contact Camera", typeof(Camera)).GetComponent<Camera>();
            view.fieldOfView = 40f;
            view.nearClipPlane = .05f;
            view.farClipPlane = 180f;
            view.cullingMask = ~LayerMask.GetMask("BridgeInterior", "UI");
            view.allowHDR = false;
            view.allowMSAA = false;
            view.useOcclusionCulling = false;
            var strip = new GameObject("Contact telemetry", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            strip.color = new Color(.02f, .05f, .09f, .86f);
            strip.raycastTarget = false;
            var rect = strip.rectTransform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 17);
            status = new GameObject("Activity", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            status.rectTransform.SetParent(rect, false);
            status.rectTransform.anchorMin = Vector2.zero;
            status.rectTransform.anchorMax = Vector2.one;
            status.rectTransform.sizeDelta = Vector2.zero;
            status.font = font;
            status.fontSize = 11;
            status.alignment = TextAlignmentOptions.Center;
            status.raycastTarget = false;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.035f, .075f, .11f);
            view.targetTexture = texture;
        }

        internal static Transform CopyModel(Transform source, Camera view)
        {
            var model = new GameObject("Preview " + source.name).transform;
            model.SetParent(view.transform, false);
            model.localPosition = Vector3.forward * 5;
            model.localRotation = Quaternion.Euler(-32, -25, 0);
            foreach (var mesh in source.GetComponentsInChildren<MeshFilter>())
            {
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(model, false);
                part.transform.localPosition = source.InverseTransformPoint(mesh.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * mesh.transform.rotation;
                part.transform.localScale = mesh.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = mesh.GetComponent<MeshRenderer>().sharedMaterials;
            }
            return model;
        }

        internal void Display(byte target, Transform model, RailState[] shots, TMP_FontAsset font, bool blocked)
        {
            bool visible = target != 0 && !blocked && gameObject.activeInHierarchy;
            if (view != null) view.enabled = visible;
            if (!visible)
            {
                dragging = false;
                if (target == 0 && current != 0)
                {
                    current = 0;
                    panel.gameObject.SetActive(false);
                    Resize(false);
                }
                return;
            }

            if (view == null) Initialize(font);
            var shot = shots[DroneCombat.SlotCount + target - 1];
            if (current != target)
            {
                current = target;
                panel.gameObject.SetActive(true);
                yaw = -32f;
                elevation = 24f;
                distance = desiredDistance = initialDistance;
                previousPosition = model.position;
                lastSequence = shot.Sequence;
                shotUntil = 0;
                speed = 0;
                dragging = false;
            }

            HandlePointer();
            distance = Mathf.Lerp(distance, desiredDistance, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            var rotation = Quaternion.Euler(elevation, yaw, 0);
            Vector3 center = model.position + Vector3.up * .08f;
            view.transform.SetPositionAndRotation(center - rotation * Vector3.forward * distance, rotation);
            UpdateStatus(model.position, shot.Sequence);
        }

        private void UpdateStatus(Vector3 position, int sequence)
        {
            float dt = Time.deltaTime;
            if (dt > 0)
            {
                float measured = Vector3.Distance(previousPosition, position) / dt;
                speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-5f * dt));
            }
            previousPosition = position;
            if (sequence != lastSequence)
            {
                lastSequence = sequence;
                if (sequence > 0) shotUntil = Time.time + .6f;
            }
            bool firing = Time.time < shotUntil;
            int rounded = Mathf.RoundToInt(speed * 10);
            if (rounded == shownSpeed && firing == showingShot) return;
            shownSpeed = rounded;
            showingShot = firing;
            status.color = firing ? new Color(1f, .55f, .24f) : new Color(.38f, .94f, .93f);
            status.SetText(firing ? "ОГОНЬ    /    {0:1} м/с" : "LIVE    /    {0:1} м/с", rounded * .1f);
        }

        private void HandlePointer()
        {
            var mouse = Mouse.current;
            if (mouse == null || Cursor.lockState == CursorLockMode.Locked)
            {
                dragging = false;
                return;
            }
            Vector2 cursor = mouse.position.ReadValue();
            bool over = RectTransformUtility.RectangleContainsScreenPoint(screen.rectTransform, cursor);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(eye, cursor))
                {
                    Resize(!expanded);
                    return;
                }
                dragging = over;
            }
            if (!mouse.leftButton.isPressed) dragging = false;
            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * .45f;
                elevation = Mathf.Clamp(elevation - delta.y * .45f, -85f, 85f);
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (over && wheel != 0)
                desiredDistance = Mathf.Clamp(desiredDistance * (wheel > 0 ? .84f : 1f / .84f), 2.8f, 24f);
        }

        private void Resize(bool large)
        {
            expanded = large;
            dragging = false;
            panel.sizeDelta = large ? new Vector2(448, 308) : new Vector2(160, 128);
        }

        private void OnDisable()
        {
            if (view != null)
                view.enabled = false;
            dragging = false;
        }

        private void OnDestroy()
        {
            if (view != null)
                Destroy(view.gameObject);
            if (texture != null)
                Destroy(texture);
        }
    }
}
