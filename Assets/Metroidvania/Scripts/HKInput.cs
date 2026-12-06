using UnityEngine;
using UnityEngine.InputSystem;

// Tüm tuş atamaları tek yerde. Tuşları değiştirmek istersen burayı düzenle.
//
// Klavye                          Gamepad
// Hareket : A/D, ← →              Sol çubuk / D-pad
// Yukarı/aşağı bak: W/S, ↑ ↓     Sol çubuk / D-pad
// Zıpla   : Boşluk veya Z         A (alt tuş)
// Saldır  : J veya X              X (sol tuş)
// Güçlü kesik: J basılı tut, bırak X basılı tut, bırak
// Büyü    : L (W/S ile yön)       RT (sağ tetik)
// Dash    : K, C veya Sol Shift   B (sağ tuş) / RB
// İyileş  : F (basılı tut)        Y (üst tuş)
// Banka otur: W veya ↑            D-pad yukarı
// Duraklat: Esc                   Start
public static class HKInput
{
    // true iken (menü açıkken) oyun girdileri okunmaz
    public static bool Blocked;

    // Duraklatma: Esc / gamepad Start (menü açıkken de çalışır)
    public static bool PausePressed
    {
        get
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.startButton.wasPressedThisFrame);
        }
    }

    public static float MoveX
    {
        get
        {
            if (Blocked) return 0f;
            float x = 0f;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            }
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                float s = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(s) > 0.3f) x = Mathf.Sign(s);
                if (pad.dpad.left.isPressed) x = -1f;
                if (pad.dpad.right.isPressed) x = 1f;
            }
            return Mathf.Clamp(x, -1f, 1f);
        }
    }

    public static float MoveY
    {
        get
        {
            if (Blocked) return 0f;
            float y = 0f;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            }
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                float s = pad.leftStick.y.ReadValue();
                if (Mathf.Abs(s) > 0.5f) y = Mathf.Sign(s);
                if (pad.dpad.down.isPressed) y = -1f;
                if (pad.dpad.up.isPressed) y = 1f;
            }
            return Mathf.Clamp(y, -1f, 1f);
        }
    }

    public static bool JumpPressed
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }
    }

    public static bool JumpHeld
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.spaceKey.isPressed || kb.zKey.isPressed))
                || (pad != null && pad.buttonSouth.isPressed);
        }
    }

    public static bool AttackHeld
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.jKey.isPressed || kb.xKey.isPressed))
                || (pad != null && pad.buttonWest.isPressed);
        }
    }

    public static bool SpellPressed
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.lKey.wasPressedThisFrame)
                || (pad != null && pad.rightTrigger.wasPressedThisFrame);
        }
    }

    public static bool AttackPressed
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.jKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame))
                || (pad != null && pad.buttonWest.wasPressedThisFrame);
        }
    }

    public static bool DashPressed
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.kKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame));
        }
    }

    public static bool FocusHeld
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.fKey.isPressed)
                || (pad != null && pad.buttonNorth.isPressed);
        }
    }

    public static bool InteractPressed
    {
        get
        {
            if (Blocked) return false;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && pad.dpad.up.wasPressedThisFrame);
        }
    }
}
