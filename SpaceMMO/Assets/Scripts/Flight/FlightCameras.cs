using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SpaceMMO
{
    internal sealed class FlightCameras
    {
        private readonly Transform root;
        private readonly Camera flightCamera, interiorCamera, windowCamera;
        private Camera menuClearCamera, backdropCamera;
        private Transform ship, bridgeInterior;
        private ShipInteriorLayout interiorLayout;
        private ShipExteriorLayout exteriorLayout;
        private float flightFarClip, sectorFarClip;
        private Vector3 cameraOffset;
        private Quaternion pilotCameraRotation;
        public float Zoom { get; private set; }

        public FlightCameras(Transform root, Camera flight, Camera interior, Camera window)
        {
            this.root = root;
            flightCamera = flight;
            interiorCamera = interior;
            windowCamera = window;
        }

        // Bind after the hull replacement so the camera anchors belong to the active ship.
        public void Bind(Transform hull, Transform bridge, ShipInteriorLayout interior,
            ShipExteriorLayout exterior, SectorDefinition sector)
        {
            ship = hull;
            bridgeInterior = bridge;
            interiorLayout = interior;
            exteriorLayout = exterior;
            int bridgeLayer = LayerMask.NameToLayer("BridgeInterior");
            int backdropLayer = LayerMask.NameToLayer(SpaceBody.BackdropLayer);

            if (bridgeLayer >= 0 && bridgeInterior)
            {
                SetLayerTree(bridgeInterior, bridgeLayer);
                int mask = 1 << bridgeLayer;
                if (flightCamera) flightCamera.cullingMask &= ~mask;
                if (windowCamera) windowCamera.cullingMask &= ~mask;
                if (interiorCamera) interiorCamera.cullingMask |= mask;
            }

            if (backdropLayer >= 0)
            {
                int bMask = 1 << backdropLayer;
                if (flightCamera) flightCamera.cullingMask &= ~bMask;
                if (windowCamera) windowCamera.cullingMask &= ~bMask;
                EnsureBackdropCamera(backdropLayer, sector);
            }
            if (windowCamera)
                windowCamera.farClipPlane = Mathf.Max(windowCamera.farClipPlane, 600f);

            static void SetLayerTree(Transform node, int targetLayer)
            {
                node.gameObject.layer = targetLayer;
                foreach (Transform child in node) SetLayerTree(child, targetLayer);
            }
        }

        private void EnsureBackdropCamera(int backdropLayer, SectorDefinition sector)
        {
            if (backdropCamera == null)
            {
                var go = new GameObject("Backdrop Camera", typeof(Camera));
                go.transform.SetParent(root, false);
                backdropCamera = go.GetComponent<Camera>();
                backdropCamera.cullingMask = 1 << backdropLayer;
                backdropCamera.depth = -10f;
                backdropCamera.nearClipPlane = 0.5f;
                backdropCamera.farClipPlane = 2400f;
                backdropCamera.useOcclusionCulling = false;
                if (backdropCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderType = CameraRenderType.Base;
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
            backdropCamera.backgroundColor = sector != null ? sector.background : Color.black;
            backdropCamera.clearFlags = sector != null && sector.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;

            if (flightCamera != null)
                flightCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            if (windowCamera != null)
                windowCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            if (interiorCamera != null)
                interiorCamera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
        }

        private void UpdateBackdropStack(bool exterior)
        {
            if (backdropCamera == null) return;
            var uac = backdropCamera.GetUniversalAdditionalCameraData();
            if (uac == null) return;
            uac.cameraStack.Clear();
            if (exterior)
            {
                if (flightCamera != null) uac.cameraStack.Add(flightCamera);
            }
            else
            {
                if (windowCamera != null) uac.cameraStack.Add(windowCamera);
                if (interiorCamera != null) uac.cameraStack.Add(interiorCamera);
            }
        }

        public void SyncBackdropCamera(Camera source)
        {
            if (backdropCamera == null || source == null) return;
            backdropCamera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            backdropCamera.orthographic = source.orthographic;
            backdropCamera.orthographicSize = source.orthographicSize;
            backdropCamera.fieldOfView = source.fieldOfView;
        }
        public void SetMenuClearCamera(bool active)
        {
            if (active && menuClearCamera == null)
            {
                var go = new GameObject("Menu Clear Camera", typeof(Camera));
                go.transform.SetParent(root, false);
                menuClearCamera = go.GetComponent<Camera>();
                menuClearCamera.cullingMask = 0;
                menuClearCamera.clearFlags = CameraClearFlags.SolidColor;
                menuClearCamera.backgroundColor = new Color32(4, 10, 18, 255);
                menuClearCamera.depth = -100f;
                menuClearCamera.allowHDR = false;
                menuClearCamera.allowMSAA = false;
                menuClearCamera.useOcclusionCulling = false;
                if (menuClearCamera.TryGetComponent<UniversalAdditionalCameraData>(out var uac))
                {
                    uac.renderShadows = false;
                    uac.renderPostProcessing = false;
                    uac.antialiasing = AntialiasingMode.None;
                    uac.requiresColorOption = CameraOverrideOption.Off;
                    uac.requiresDepthOption = CameraOverrideOption.Off;
                }
            }
            if (menuClearCamera != null) menuClearCamera.gameObject.SetActive(active);
            if (backdropCamera != null) backdropCamera.gameObject.SetActive(!active);
        }

        public void InitializeView(Vector3 position, float sectorSize)
        {
            flightFarClip = Mathf.Max(flightCamera.farClipPlane, 320f);
            flightCamera.farClipPlane = flightFarClip;
            Zoom = Mathf.Max(8f, flightCamera.orthographicSize);
            sectorFarClip = Mathf.Max(flightFarClip, sectorSize);
            OptimizeCockpitCameras();
            cameraOffset = flightCamera.transform.position - position;
            pilotCameraRotation = flightCamera.transform.rotation;
        }

        public void RestoreZoom(float zoom) => Zoom = flightCamera.orthographicSize = zoom;

        public void Scroll(float notches) => Zoom = Mathf.Clamp(Zoom - notches * 2.8f, 6f, 54f);

        public void Follow(Vector3 shipCenter, float deltaTime)
        {
            flightCamera.transform.position = new Vector3(shipCenter.x, shipCenter.y * 0.65f, shipCenter.z) + cameraOffset;
            if (flightCamera.orthographic && Zoom > 1f)
                flightCamera.orthographicSize = Mathf.Lerp(flightCamera.orthographicSize, Zoom, 1f - Mathf.Exp(-14f * deltaTime));
        }

        public void SetView(bool exterior, bool sight, bool piloting, float pitch,
            float pilotLookDown, float gunFieldOfView)
        {
            flightCamera.orthographic = !sight;
            flightCamera.nearClipPlane = sight ? 0.15f : 0.3f;
            flightCamera.farClipPlane = sight ? sectorFarClip : flightFarClip;
            if (sight)
                flightCamera.fieldOfView = gunFieldOfView;
            else
                flightCamera.transform.rotation = pilotCameraRotation;
            flightCamera.gameObject.SetActive(exterior);
            interiorCamera.gameObject.SetActive(!exterior);
            if (piloting && !sight)
            {
                interiorCamera.transform.SetPositionAndRotation(
                    interiorLayout != null && interiorLayout.pilotView != null
                        ? interiorLayout.pilotView.position : bridgeInterior.TransformPoint(new Vector3(0, 1.65f, 3.35f)),
                    interiorLayout != null && interiorLayout.pilotView != null
                        ? interiorLayout.pilotView.rotation : bridgeInterior.rotation * Quaternion.Euler(pilotLookDown, 0f, 0f));
            }
            else
            {
                interiorCamera.transform.localPosition = new Vector3(0, 1.62f, 0);
                interiorCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            if (windowCamera != null)
                windowCamera.enabled = !exterior;
            UpdateBackdropStack(exterior);
            SyncBackdropCamera(exterior ? flightCamera : windowCamera);
        }

        public void UpdateGunCamera(float gunPitch, float gunYaw, Vector3 gunViewOffset)
        {
            Quaternion aimRot = Quaternion.Euler(gunPitch, gunYaw, 0f);
            if (exteriorLayout != null && exteriorLayout.turretMount != null)
                exteriorLayout.turretMount.rotation = aimRot;
            Vector3 camPos = exteriorLayout != null && exteriorLayout.gunView != null
                ? exteriorLayout.gunView.position
                : ship.TransformPoint(gunViewOffset);
            flightCamera.transform.SetPositionAndRotation(camPos, aimRot);
        }

        public void UpdateWindowView(Vector3 bridgeOffsetOnShip)
        {
            if (windowCamera == null || bridgeInterior == null)
                return;

            Transform eyes = interiorCamera.transform;
            Transform origin = interiorLayout != null && interiorLayout.bridgeOrigin != null
                ? interiorLayout.bridgeOrigin : bridgeInterior;
            Vector3 localEyes = origin.InverseTransformPoint(eyes.position);
            Quaternion localLook = Quaternion.Inverse(origin.rotation) * eyes.rotation;
            Transform anchor = exteriorLayout != null ? exteriorLayout.bridgeAnchor : null;
            windowCamera.transform.SetPositionAndRotation(
                anchor != null ? anchor.TransformPoint(localEyes) : ship.TransformPoint(localEyes + bridgeOffsetOnShip),
                (anchor != null ? anchor.rotation : ship.rotation) * localLook);
        }

        private void OptimizeCockpitCameras()
        {
            ConfigureCockpit(interiorCamera, 28f);
            ConfigureCockpit(windowCamera, 180f);
        }

        private static void ConfigureCockpit(Camera camera, float farClip)
        {
            if (!camera) return;
            camera.farClipPlane = farClip;
            camera.allowMSAA = false;
            camera.allowHDR = false;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }
    }
}
