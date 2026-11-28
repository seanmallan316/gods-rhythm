// Minimal signatures of com.unity.inputsystem used by God's Rhythm, for compile checks only.
namespace UnityEngine.InputSystem.Controls
{
    public class InputControl<T> where T : struct { public T ReadValue() => default; }
    public class ButtonControl : InputControl<float> { public bool isPressed => false; public bool wasPressedThisFrame => false; public bool wasReleasedThisFrame => false; }
    public class KeyControl : ButtonControl { }
    public class Vector2Control : InputControl<UnityEngine.Vector2> { }
    public class StickControl : Vector2Control { }
    public class DeltaControl : Vector2Control { }
}
namespace UnityEngine.InputSystem
{
    using UnityEngine.InputSystem.Controls;
    public class InputDevice { }
    public class Keyboard : InputDevice
    {
        public static Keyboard current { get; }
        public KeyControl wKey, aKey, sKey, dKey, qKey, eKey, jKey, kKey, lKey, semicolonKey, spaceKey, leftShiftKey, leftAltKey,
            upArrowKey, downArrowKey, leftArrowKey, rightArrowKey, f1Key, escapeKey, digit1Key, digit2Key, digit3Key, digit4Key;
    }
    public class Pointer : InputDevice { public Vector2Control position; public DeltaControl delta; }
    public class Mouse : Pointer { public static Mouse current { get; } public ButtonControl leftButton, rightButton, middleButton; }
    public class Gamepad : InputDevice
    {
        public static Gamepad current { get; }
        public StickControl leftStick, rightStick;
        public ButtonControl buttonSouth, buttonEast, buttonWest, buttonNorth, leftShoulder, rightShoulder, leftTrigger, rightTrigger, selectButton, startButton;
    }
}
