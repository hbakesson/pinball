using UnityEngine;
using UnityEngine.InputSystem;

// All player input in one place: keyboard + gamepad (Xbox layout). Debug* overrides let the CLI drive the game.
//
// Xbox controller:  LB / LT  left flipper     RB / RT  right flipper     A (hold)  plunger
//                   Y / X    nudge            Menu     pause             B         back
//                   D-pad / left stick: menu navigation, A confirm
//
// Siri Remote (tvOS): in play the touch surface reports absolute positions, so resting a thumb on
//                   the left / right half holds that flipper. Click = plunger, Play/Pause = nudge,
//                   Menu = pause / back (exits to the Home screen only from the title).
public static class PinballInput
{
    public static bool DebugLeft, DebugRight, DebugPlunger, DebugNudge;

    // Which device the player touched last, so on-screen prompts can match it.
    public static bool UsingGamepad { get; private set; }
    // The active pad is an Apple TV Siri Remote (touch surface + click), not a full controller.
    public static bool UsingRemote => UsingGamepad && G != null && IsRemote(G);
    static bool IsRemote(Gamepad g)
    {
        var p = g.description.product ?? "";
        return p.IndexOf("remote", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
    public static event System.Action DeviceChanged;

    const float TriggerPress = 0.35f;
    static float rumbleUntil = -1f;

    // Initials entry: WASD/Space stop acting as menu keys so they can be typed.
    public static bool TextEntry;
    static readonly System.Collections.Generic.Queue<char> typed = new();
    static Keyboard hooked;
    static void OnText(char c) { if (TextEntry && typed.Count < 8) typed.Enqueue(c); }
    public static bool TryTypedLetter(out char c)
    {
        while (typed.Count > 0) { c = char.ToUpperInvariant(typed.Dequeue()); if (c >= 'A' && c <= 'Z') return true; }
        c = '\0'; return false;
    }
    public static bool ErasePressed => TextEntry && ((K != null && K.backspaceKey.wasPressedThisFrame) || (G != null && G.buttonEast.wasPressedThisFrame));
    static bool Wasd => !TextEntry;
    public static bool EntryDonePressed => TextEntry && ((K != null && K.escapeKey.wasPressedThisFrame) || (G != null && G.startButton.wasPressedThisFrame));

    static Keyboard K => Keyboard.current;
    static Gamepad G => Gamepad.current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        DebugLeft = DebugRight = DebugPlunger = DebugNudge = false;
        UsingGamepad = false;
        DeviceChanged = null;
        TextEntry = false;
        typed.Clear();
        hooked = null;
        rumbleUntil = -1f;
        remoteMode = -1;
    }

    // ---------------- gameplay ----------------

    public static bool Left =>
        DebugLeft
        || (K != null && (K.leftShiftKey.isPressed || K.zKey.isPressed || K.leftArrowKey.isPressed || K.aKey.isPressed))
        || (G != null && (G.leftShoulder.isPressed || G.leftTrigger.ReadValue() > TriggerPress || G.dpad.left.isPressed));

    public static bool Right =>
        DebugRight
        || (K != null && (K.rightShiftKey.isPressed || K.slashKey.isPressed || K.rightArrowKey.isPressed || K.dKey.isPressed))
        || (G != null && (G.rightShoulder.isPressed || G.rightTrigger.ReadValue() > TriggerPress || G.dpad.right.isPressed));

    public static bool Plunger =>
        DebugPlunger
        || (K != null && (K.spaceKey.isPressed || K.downArrowKey.isPressed || K.sKey.isPressed))
        || (G != null && (G.buttonSouth.isPressed || G.dpad.down.isPressed));

    public static bool NudgePressed =>
        DebugNudge
        || (K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame || K.nKey.wasPressedThisFrame))
        || (G != null && (G.buttonNorth.wasPressedThisFrame || G.buttonWest.wasPressedThisFrame));

    // ---------------- menus ----------------

    public static bool StartPressed =>
        (K != null && (K.spaceKey.wasPressedThisFrame || K.enterKey.wasPressedThisFrame))
        || (G != null && (G.buttonSouth.wasPressedThisFrame || G.startButton.wasPressedThisFrame));

    public static bool PausePressed =>
        (K != null && (K.escapeKey.wasPressedThisFrame || K.pKey.wasPressedThisFrame))
        || (G != null && G.startButton.wasPressedThisFrame);

    public static bool BackPressed =>
        (K != null && K.escapeKey.wasPressedThisFrame)
        || (G != null && (G.buttonEast.wasPressedThisFrame || G.startButton.wasPressedThisFrame || G.selectButton.wasPressedThisFrame));

    public static bool UpPressed =>
        (K != null && (K.upArrowKey.wasPressedThisFrame || (Wasd && K.wKey.wasPressedThisFrame)))
        || (G != null && (G.dpad.up.wasPressedThisFrame || G.leftStick.up.wasPressedThisFrame));

    public static bool DownPressed =>
        (K != null && (K.downArrowKey.wasPressedThisFrame || (Wasd && K.sKey.wasPressedThisFrame)))
        || (G != null && (G.dpad.down.wasPressedThisFrame || G.leftStick.down.wasPressedThisFrame));

    public static bool LeftPressed =>
        (K != null && (K.leftArrowKey.wasPressedThisFrame || (Wasd && K.aKey.wasPressedThisFrame)))
        || (G != null && (G.dpad.left.wasPressedThisFrame || G.leftStick.left.wasPressedThisFrame || G.leftShoulder.wasPressedThisFrame));

    public static bool RightPressed =>
        (K != null && (K.rightArrowKey.wasPressedThisFrame || (Wasd && K.dKey.wasPressedThisFrame)))
        || (G != null && (G.dpad.right.wasPressedThisFrame || G.leftStick.right.wasPressedThisFrame || G.rightShoulder.wasPressedThisFrame));

    public static bool ConfirmPressed =>
        (K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame || (Wasd && K.spaceKey.wasPressedThisFrame)))
        || (G != null && G.buttonSouth.wasPressedThisFrame);

    // ---------------- rumble + device tracking ----------------

    // low = heavy motor, high = light motor (0..1). Scaled by the SFX volume so "quiet" also means "calm".
    public static void Rumble(float low, float high, float seconds)
    {
        var g = G;
        if (g == null || !UsingGamepad) return;
        float k = Mathf.Lerp(0.4f, 1f, Sfx.SfxGain);
        g.SetMotorSpeeds(Mathf.Clamp01(low * k), Mathf.Clamp01(high * k));
        rumbleUntil = Mathf.Max(rumbleUntil, Time.unscaledTime + seconds);
    }

    public static void StopRumble()
    {
        rumbleUntil = -1f;
        foreach (var g in Gamepad.all) g.SetMotorSpeeds(0f, 0f);
    }

    // Call once per frame (PinballGame.Update).
    public static void Tick()
    {
        if (K != hooked)
        {
            if (hooked != null) hooked.onTextInput -= OnText;
            hooked = K;
            if (hooked != null) hooked.onTextInput += OnText;
        }
        if (!TextEntry) typed.Clear();
        ApplyRemoteMode();
        if (rumbleUntil > 0f && Time.unscaledTime >= rumbleUntil) StopRumble();

        bool pad = UsingGamepad;
        if (G != null && G.wasUpdatedThisFrame && AnyGamepadActivity(G)) pad = true;
        else if (K != null && K.anyKey.wasPressedThisFrame) pad = false;
        if (pad != UsingGamepad)
        {
            UsingGamepad = pad;
            if (!pad) StopRumble();
            DeviceChanged?.Invoke();
        }
    }

    // tvOS: absolute touch positions only while playing (flippers by side); relative swipes in
    // menus so the touch surface navigates. Menu exits to Home only from the title screen.
    static int remoteMode = -1;
    static void ApplyRemoteMode()
    {
        var game = PinballGame.I;
        int mode = game == null ? 0 : (int)game.State + 1;
        if (mode == remoteMode) return;
        remoteMode = mode;
#if UNITY_TVOS && !UNITY_EDITOR
        bool playing = game != null && game.State == GameState.Playing;
        UnityEngine.tvOS.Remote.reportAbsoluteDpadValues = playing;
        UnityEngine.tvOS.Remote.allowExitToHome = game == null || game.State == GameState.Title;
        UnityEngine.tvOS.Remote.allowRemoteRotation = false;
        UnityEngine.tvOS.Remote.touchesEnabled = false;
#endif
    }

    static bool AnyGamepadActivity(Gamepad g)
    {
        foreach (var c in g.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && !c.synthetic && b.wasPressedThisFrame) return true;
        return g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.rightStick.ReadValue().sqrMagnitude > 0.25f;
    }
}
