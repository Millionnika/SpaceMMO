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
        private readonly Transform[] copies = new Transform[2];
        private Camera view;
        private RenderTexture texture;
        private byte current;
        private bool expanded;
        private bool dragging;

        public bool Contains(Vector2 cursor) => panel.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(panel, cursor);

        private void Initialize()
        {
            texture = new RenderTexture(640, 400, 24);
            screen.texture = texture;
            view = new GameObject("Contact Camera", typeof(Camera)).GetComponent<Camera>();
            view.transform.SetPositionAndRotation(new Vector3(0, -500, 0), Quaternion.identity);
            view.orthographic = true;
            view.orthographicSize = 0.94f;
            view.farClipPlane = 9;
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

        public void Display(byte target, Transform first, Transform second)
        {
            if (!gameObject.activeInHierarchy)
                return;
            if (view != null)
                view.enabled = target != 0;
            if (current != target)
            {
                if (current != 0)
                    copies[current - 1].gameObject.SetActive(false);
                current = target;
                panel.gameObject.SetActive(target != 0);
                if (view != null)
                    view.enabled = target != 0;
                if (target == 0)
                    return;
                if (view == null)
                    Initialize();
                copies[target - 1] ??= CopyModel(target == 1 ? first : second, view);
                copies[target - 1].gameObject.SetActive(true);
                Resize(false);
            }
            var mouse = Mouse.current;
            if (target == 0 || mouse == null)
                return;
            Vector2 cursor = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(eye, cursor))
                    Resize(!expanded);
                else
                    dragging = RectTransformUtility.RectangleContainsScreenPoint(screen.rectTransform, cursor);
            }
            if (!mouse.leftButton.isPressed)
                dragging = false;
            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                copies[target - 1].Rotate(delta.y * .5f, -delta.x * .5f, 0, Space.World);
            }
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
