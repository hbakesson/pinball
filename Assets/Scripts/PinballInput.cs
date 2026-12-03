using UnityEngine;
using UnityEngine.InputSystem;

// All player input in one place. Debug* overrides let the CLI drive the game for verification.
public static class PinballInput
{
    public static bool DebugLeft, DebugRight, DebugPlunger;

    static Keyboard K => Keyboard.current;

    public static bool Left =>
        DebugLeft || (K != null && (K.leftShiftKey.isPressed || K.zKey.isPressed || K.leftArrowKey.isPressed || K.aKey.isPressed));

    public static bool Right =>
        DebugRight || (K != null && (K.rightShiftKey.isPressed || K.slashKey.isPressed || K.rightArrowKey.isPressed || K.dKey.isPressed));

    public static bool Plunger =>
        DebugPlunger || (K != null && (K.spaceKey.isPressed || K.downArrowKey.isPressed || K.sKey.isPressed));

    public static bool DebugNudge;
    public static bool NudgePressed => DebugNudge || (K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame || K.nKey.wasPressedThisFrame));

    public static bool StartPressed => K != null && (K.spaceKey.wasPressedThisFrame || K.enterKey.wasPressedThisFrame);
    public static bool PausePressed => K != null && (K.escapeKey.wasPressedThisFrame || K.pKey.wasPressedThisFrame);
    public static bool BackPressed => K != null && K.escapeKey.wasPressedThisFrame;
    public static bool UpPressed => K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame);
    public static bool DownPressed => K != null && (K.downArrowKey.wasPressedThisFrame || K.sKey.wasPressedThisFrame);
    public static bool LeftPressed => K != null && (K.leftArrowKey.wasPressedThisFrame || K.aKey.wasPressedThisFrame);
    public static bool RightPressed => K != null && (K.rightArrowKey.wasPressedThisFrame || K.dKey.wasPressedThisFrame);
    public static bool ConfirmPressed => K != null && (K.enterKey.wasPressedThisFrame || K.spaceKey.wasPressedThisFrame);
}
