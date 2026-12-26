using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceMMO
{
    // One instance per flight. Device reads stay lazy while menus or the map own input.
    internal sealed class FlightInput
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private Vector2 pilotLookRate;
        private float centerUntil;

        public void BeginFrame()
        {
            keyboard = Keyboard.current;
            mouse = Mouse.current;
        }

        public bool HasKeyboard => keyboard != null;
        public bool HasMouse => mouse != null;
        public bool CursorCaptured { get; private set; }
        public Vector2 Pointer => mouse?.position.ReadValue() ?? Vector2.negativeInfinity;
        public Vector2 Delta => mouse?.delta.ReadValue() ?? Vector2.zero;
        public float Wheel => mouse?.scroll.ReadValue().y ?? 0f;
        public bool Click => mouse?.leftButton.wasPressedThisFrame == true;
        public bool Held => mouse?.leftButton.isPressed == true;
        public bool RightClick => mouse?.rightButton.wasPressedThisFrame == true;
        public bool Pan => HasMouse && (mouse.rightButton.isPressed || mouse.middleButton.isPressed);

        public bool FreeCursor => HasKeyboard && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
        public bool ToggleCursor => HasKeyboard && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
        public bool Shift => keyboard?.shiftKey.isPressed == true;
        public bool Approach => Shift && keyboard.aKey.wasPressedThisFrame;
        public bool Cancel => keyboard?.escapeKey.wasPressedThisFrame == true;
        public bool Inventory => keyboard?.iKey.wasPressedThisFrame == true;
        public bool Dock => keyboard?.bKey.wasPressedThisFrame == true;
        public bool Map => keyboard?.mKey.wasPressedThisFrame == true;
        public bool ResumeRoute => keyboard?.rKey.wasPressedThisFrame == true;
        public bool Interact => keyboard?.eKey.wasPressedThisFrame == true;
        public bool Jump => keyboard?.fKey.wasPressedThisFrame == true;
        public bool Sight => keyboard?.gKey.wasPressedThisFrame == true;
        public bool ChangeView => keyboard?.vKey.wasPressedThisFrame == true;
        public bool NextTarget => keyboard?.tabKey.wasPressedThisFrame == true;
        public bool Fire => keyboard?.spaceKey.wasPressedThisFrame == true;
        public bool AutoRetarget => keyboard?.tKey.wasPressedThisFrame == true;
        public bool Orbit => keyboard?.oKey.wasPressedThisFrame == true;

        public int OrbitPreset => !HasKeyboard ? -1 :
            keyboard.digit1Key.wasPressedThisFrame ? 0 :
            keyboard.digit2Key.wasPressedThisFrame ? 1 :
            keyboard.digit3Key.wasPressedThisFrame ? 2 : -1;

        public Vector2 Axes => !HasKeyboard ? Vector2.zero : new Vector2(
            Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed && !Shift),
            Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));

        public void ResetLook() => pilotLookRate = Vector2.zero;

        public PilotCommand ReadPilotCommand(Vector2 axes, bool usePointer, bool docked,
            float lookSensitivity, float turnRate)
        {
            bool capture = !usePointer;
            bool captureChanged = CursorCaptured != capture;
            if (captureChanged)
                SetCursorCaptured(capture);

            var height = HeightCommand.Hold;
            if (keyboard != null && !docked)
            {
                // Repeat short taps across several network ticks.
                if (keyboard.xKey.isPressed) centerUntil = Time.unscaledTime + .15f;
                else if (keyboard.zKey.isPressed || keyboard.cKey.isPressed) centerUntil = 0f;
                if (Time.unscaledTime < centerUntil) height = HeightCommand.Center;
                else if (keyboard.zKey.isPressed != keyboard.cKey.isPressed)
                    height = keyboard.zKey.isPressed ? HeightCommand.Up : HeightCommand.Down;
            }

            if (usePointer || captureChanged || mouse == null || docked)
                pilotLookRate = Vector2.zero;
            else
            {
                float seconds = Mathf.Max(Time.unscaledDeltaTime, .001f);
                Vector2 motion = Delta;
                Vector2 target = motion * (lookSensitivity / (seconds * turnRate));
                target = new Vector2(Mathf.Clamp(target.x, -1f, 1f), Mathf.Clamp(-target.y, -1f, 1f));
                pilotLookRate = Vector2.Lerp(pilotLookRate, target, 1f - Mathf.Exp(-24f * seconds));
                if (pilotLookRate.sqrMagnitude < .0004f)
                    pilotLookRate = Vector2.zero;
            }
            if (height == HeightCommand.Center) pilotLookRate.y = 0f;
            return new PilotCommand(axes.y, pilotLookRate.x, axes.x, pilotLookRate.y, height);
        }

        public void SetCursorCaptured(bool captured)
        {
            CursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        private static float Axis(bool positive, bool negative) =>
            (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
