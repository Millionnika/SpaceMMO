using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceMMO
{
    /// <summary>
    /// 3D-превью выбранной цели в изолированной точке (-1800 по Y), чтобы вторая камера
    /// не рендерила повторно весь сектор и не вызывала просадку FPS.
    /// </summary>
    public sealed class ContactPreview : MonoBehaviour
    {
        private static readonly Vector3 IsolationOrigin = new Vector3(0f, -1800f, 0f);

        public RawImage screen;
        public RectTransform eye;
        public RectTransform panel;
        [SerializeField, Range(3f, 16f)] private float initialDistance = 5.5f;
        private float yaw, elevation, distance, desiredDistance;
        private TMP_Text contactName;
        private Camera view;
        private RenderTexture texture;
        private Transform isolatedModel;
        private Transform lastSourceModel;
        private float previewRadius = 2.2f;
        private int current;
        private bool expanded;
        internal bool Expanded => expanded && panel.gameObject.activeInHierarchy;
        private bool dragging;

        public bool Contains(Vector2 cursor) => panel.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(panel, cursor);

        private float previewTimer;

        private void Initialize(TMP_FontAsset font)
        {
            texture = new RenderTexture(384, 256, 16);
            screen.texture = texture;
            view = new GameObject("Contact Camera", typeof(Camera)).GetComponent<Camera>();
            view.fieldOfView = 38f;
            view.nearClipPlane = .05f;
            view.farClipPlane = 45f;
            view.cullingMask = 1;
            view.allowHDR = false;
            view.allowMSAA = false;
            view.useOcclusionCulling = false;
            view.enabled = false;
            if (view.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var uac))
            {
                uac.renderShadows = false;
                uac.renderPostProcessing = false;
                uac.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
                uac.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
                uac.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
            }
            var strip = new GameObject("Contact title", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            strip.color = new Color(.02f, .05f, .09f, .86f);
            strip.raycastTarget = false;
            var rect = strip.rectTransform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 17);
            contactName = new GameObject("Ship name", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            contactName.rectTransform.SetParent(rect, false);
            contactName.rectTransform.anchorMin = Vector2.zero;
            contactName.rectTransform.anchorMax = Vector2.one;
            contactName.rectTransform.sizeDelta = Vector2.zero;
            contactName.font = font;
            contactName.fontSize = 11;
            contactName.color = new Color(.83f, .92f, .96f);
            contactName.alignment = TextAlignmentOptions.Center;
            contactName.raycastTarget = false;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.035f, .075f, .11f);
            view.targetTexture = texture;
        }

        internal static Transform CopyModel(Transform source, Camera view)
        {
            var model = new GameObject("Preview " + source.name).transform;
            if (view != null)
            {
                model.SetParent(view.transform, false);
                model.localPosition = Vector3.forward * 5;
                model.localRotation = Quaternion.Euler(-32, -25, 0);
            }
            foreach (var mesh in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mesh.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                string n = mesh.name;
                string p = mesh.transform.parent != null ? mesh.transform.parent.name : string.Empty;
                if (n.Contains("CoreFlame") || n.Contains("OuterPlume") || n.Contains("GlowHalo")
                    || p.Contains("CoreFlame") || p.Contains("OuterPlume") || p.Contains("EngineThruster")
                    || n.Contains("Energy Shield"))
                    continue;
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(model, false);
                part.transform.localPosition = source.InverseTransformPoint(mesh.transform.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * mesh.transform.rotation;
                part.transform.localScale = mesh.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            return model;
        }

        private void RebuildIsolatedModel(Transform source)
        {
            if (isolatedModel != null) Destroy(isolatedModel.gameObject);
            isolatedModel = null;
            lastSourceModel = source;
            if (source == null) return;

            isolatedModel = CopyModel(source, null);
            isolatedModel.position = IsolationOrigin;
            isolatedModel.rotation = Quaternion.identity;
            var bounds = new Bounds(IsolationOrigin, Vector3.zero);
            bool has = false;
            foreach (var mr in isolatedModel.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (!has) { bounds = mr.bounds; has = true; }
                else bounds.Encapsulate(mr.bounds);
            }
            if (has)
            {
                isolatedModel.position += IsolationOrigin - bounds.center;
                previewRadius = Mathf.Max(0.8f, bounds.extents.magnitude);
            }
            else
            {
                previewRadius = 2.2f;
            }
        }

        internal void Display(int target, Transform model, string title, TMP_FontAsset font, bool blocked)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            bool showPanel = !blocked && gameObject.activeInHierarchy;
            bool hasTarget = showPanel && target != 0 && model != null;
            panel.gameObject.SetActive(showPanel);
            if (view != null) view.enabled = false;
            for (int i = 0; i < panel.childCount; i++)
            {
                var child = panel.GetChild(i);
                // Keep the frame visible while hiding the target and its controls.
                if (child.name is not ("Top" or "Bottom" or "Left" or "Right") &&
                    child.gameObject.activeSelf != hasTarget)
                    child.gameObject.SetActive(hasTarget);
            }
            if (!hasTarget)
            {
                dragging = false;
                if (current != 0)
                {
                    current = 0;
                    lastSourceModel = null;
                    if (isolatedModel != null) Destroy(isolatedModel.gameObject);
                    isolatedModel = null;
                    Resize(false);
                }
                return;
            }

            if (view == null) Initialize(font);
            if (contactName.text != title) contactName.text = title;
            bool forceRender = false;
            if (current != target || lastSourceModel != model)
            {
                current = target;
                RebuildIsolatedModel(model);
                panel.gameObject.SetActive(true);
                yaw = -35f;
                elevation = 22f;
                distance = desiredDistance = Mathf.Clamp(previewRadius * 2.4f, 2.5f, initialDistance * 1.4f);
                dragging = false;
                forceRender = true;
            }
            else if (!panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(true);
                forceRender = true;
            }

            HandlePointer();
            if (!dragging) yaw = Mathf.Repeat(yaw + Time.unscaledDeltaTime * 12f, 360f);
            distance = Mathf.Lerp(distance, desiredDistance, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            var rotation = Quaternion.Euler(elevation, yaw, 0f);
            view.transform.SetPositionAndRotation(IsolationOrigin - rotation * Vector3.forward * distance, rotation);

            // Рендерим превью вручную только при перетаскивании или на 20 Гц, чтобы вторая URP-камера не резала FPS.
            previewTimer -= Time.unscaledDeltaTime;
            if (forceRender || dragging || previewTimer <= 0f)
            {
                previewTimer = 0.05f;
                view.Render();
            }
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
                desiredDistance = Mathf.Clamp(desiredDistance * (wheel > 0 ? .84f : 1f / .84f), 2.2f, 22f);
        }

        private void Resize(bool large)
        {
            expanded = large;
            dragging = false;
            panel.sizeDelta = large ? new Vector2(448, 308) : new Vector2(232, 128);
        }

        private void OnDisable()
        {
            if (view != null)
                view.enabled = false;
            dragging = false;
        }

        private void OnDestroy()
        {
            if (isolatedModel != null) Destroy(isolatedModel.gameObject);
            if (view != null) Destroy(view.gameObject);
            if (texture != null) Destroy(texture);
        }
    }
}
