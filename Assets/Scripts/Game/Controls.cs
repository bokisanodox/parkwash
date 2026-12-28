using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// tipke i mis na jednom mjestu, radi i s novim i sa starim input sistemom
public static class Controls
{
#if ENABLE_INPUT_SYSTEM
    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;

    public static Vector2 Look => M != null ? M.delta.ReadValue() : Vector2.zero;
    public static bool Fire => M != null && M.leftButton.isPressed;
    public static bool FireDown => M != null && M.leftButton.wasPressedThisFrame;
    public static bool Sprint => K != null && K.leftShiftKey.isPressed;
    public static bool Escape => K != null && K.escapeKey.wasPressedThisFrame;
    public static bool ToggleFps => K != null && K.f3Key.wasPressedThisFrame;
    public static bool TestWin => K != null && K.f5Key.wasPressedThisFrame;

    public static Vector2 Move
    {
        get
        {
            if (K == null) return Vector2.zero;
            float x = (K.dKey.isPressed || K.rightArrowKey.isPressed ? 1 : 0) - (K.aKey.isPressed || K.leftArrowKey.isPressed ? 1 : 0);
            float y = (K.wKey.isPressed || K.upArrowKey.isPressed ? 1 : 0) - (K.sKey.isPressed || K.downArrowKey.isPressed ? 1 : 0);
            return new Vector2(x, y);
        }
    }

    public static bool Digit(int n)
    {
        if (K == null) return false;
        switch (n)
        {
            case 1: return K.digit1Key.wasPressedThisFrame;
            case 2: return K.digit2Key.wasPressedThisFrame;
            case 3: return K.digit3Key.wasPressedThisFrame;
            case 4: return K.digit4Key.wasPressedThisFrame;
            case 5: return K.digit5Key.wasPressedThisFrame;
            case 6: return K.digit6Key.wasPressedThisFrame;
            case 7: return K.digit7Key.wasPressedThisFrame;
            case 8: return K.digit8Key.wasPressedThisFrame;
            case 9: return K.digit9Key.wasPressedThisFrame;
            case 0: return K.digit0Key.wasPressedThisFrame;
        }
        return false;
    }

    // tipkanje u meniju igre. projekt koristi samo novi Input System, a tada OnGUI ne dobije tipke
    public static event System.Action<char> Typed;
    static Keyboard hooked;
    static void Fwd(char c) => Typed?.Invoke(c);
    public static void Listen(bool on)
    {
        if (hooked != null) { hooked.onTextInput -= Fwd; hooked = null; }
        if (on && K != null) { hooked = K; hooked.onTextInput += Fwd; }
    }
    public static bool Backspace => K != null && K.backspaceKey.wasPressedThisFrame;
    public static bool Enter => K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame);
#else
    public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
    public static bool Fire => Input.GetMouseButton(0);
    public static bool FireDown => Input.GetMouseButtonDown(0);
    public static bool Sprint => Input.GetKey(KeyCode.LeftShift);
    public static bool Escape => Input.GetKeyDown(KeyCode.Escape);
    public static bool ToggleFps => Input.GetKeyDown(KeyCode.F3);
    public static bool TestWin => Input.GetKeyDown(KeyCode.F5);
    public static Vector2 Move => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
    public static bool Digit(int n) => Input.GetKeyDown(KeyCode.Alpha0 + n);

    public static event System.Action<char> Typed;
    public static void Listen(bool on) { if (on && false) Typed?.Invoke(' '); }
    public static bool Backspace => Input.GetKeyDown(KeyCode.Backspace);
    public static bool Enter => Input.GetKeyDown(KeyCode.Return);
#endif
}
