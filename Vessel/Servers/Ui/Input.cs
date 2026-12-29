using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.RmlUi;

namespace Vessel.Servers;

public static partial class UiServer
{
    internal static void ProcessEvent(SDL.Event e)
    {
        if (_context is null || _window == IntPtr.Zero)
            return;

        SDL.GetWindowSizeInPixels(_window, out int pixelW, out int pixelH);
        SDL.GetWindowSize(_window, out int logicalW, out int logicalH);
        float mouseScaleX = logicalW > 0 ? (float)pixelW / logicalW : 1.0f;
        float mouseScaleY = logicalH > 0 ? (float)pixelH / logicalH : 1.0f;

        var type = (SDL.EventType)e.Type;
        switch (type)
        {
            case SDL.EventType.WindowPixelSizeChanged:
            case SDL.EventType.WindowResized:
                if (pixelW > 0 && pixelH > 0)
                {
                    _context.Dimensions = new Vector2i(pixelW, pixelH);
                    _context.DensityIndependentPixelRatio = mouseScaleX;
                }
                break;

            case SDL.EventType.MouseMotion:
                _context.ProcessMouseMove(
                    (int)MathF.Round(e.Motion.X * mouseScaleX),
                    (int)MathF.Round(e.Motion.Y * mouseScaleY),
                    GetCurrentModifiers());
                break;

            case SDL.EventType.MouseButtonDown:
            {
                int button = MapMouseButton(e.Button.Button);
                if (button >= 0)
                    _context.ProcessMouseButtonDown(button, GetCurrentModifiers());
                break;
            }

            case SDL.EventType.MouseButtonUp:
            {
                int button = MapMouseButton(e.Button.Button);
                if (button >= 0)
                    _context.ProcessMouseButtonUp(button, GetCurrentModifiers());
                break;
            }

            case SDL.EventType.MouseWheel:
                _context.ProcessMouseWheel(new Vector2(-e.Wheel.X, -e.Wheel.Y), GetCurrentModifiers());
                break;

            case SDL.EventType.WindowMouseLeave:
                _context.ProcessMouseLeave();
                break;

            case SDL.EventType.KeyDown:
                _context.ProcessKeyDown(MapKeycode(e.Key.Key), MapModifiers(e.Key.Mod));
                break;

            case SDL.EventType.KeyUp:
                _context.ProcessKeyUp(MapKeycode(e.Key.Key), MapModifiers(e.Key.Mod));
                break;

            case SDL.EventType.TextInput:
                if (e.Text.Text != IntPtr.Zero)
                {
                    string? text = Marshal.PtrToStringUTF8(e.Text.Text);
                    if (!string.IsNullOrEmpty(text))
                        _context.ProcessTextInput(text);
                }
                break;
        }
    }

    private static int MapMouseButton(byte sdlButton) => sdlButton switch
    {
        1 => 0, // Left
        3 => 1, // Right
        2 => 2, // Middle
        _ => -1
    };

    private static KeyModifier GetCurrentModifiers() => MapModifiers(SDL.GetModState());

    private static KeyModifier MapModifiers(SDL.Keymod mod)
    {
        KeyModifier result = KeyModifier.None;
        if ((mod & SDL.Keymod.Ctrl) != 0) result |= KeyModifier.Ctrl;
        if ((mod & SDL.Keymod.Shift) != 0) result |= KeyModifier.Shift;
        if ((mod & SDL.Keymod.Alt) != 0) result |= KeyModifier.Alt;
        if ((mod & SDL.Keymod.GUI) != 0) result |= KeyModifier.Meta;
        if ((mod & SDL.Keymod.Caps) != 0) result |= KeyModifier.CapsLock;
        if ((mod & SDL.Keymod.Num) != 0) result |= KeyModifier.NumLock;
        if ((mod & SDL.Keymod.Scroll) != 0) result |= KeyModifier.ScrollLock;
        return result;
    }

    private static KeyIdentifier MapKeycode(SDL.Keycode key) => key switch
    {
        SDL.Keycode.Space => KeyIdentifier.Space,

        SDL.Keycode.Alpha0 => KeyIdentifier.D0,
        SDL.Keycode.Alpha1 => KeyIdentifier.D1,
        SDL.Keycode.Alpha2 => KeyIdentifier.D2,
        SDL.Keycode.Alpha3 => KeyIdentifier.D3,
        SDL.Keycode.Alpha4 => KeyIdentifier.D4,
        SDL.Keycode.Alpha5 => KeyIdentifier.D5,
        SDL.Keycode.Alpha6 => KeyIdentifier.D6,
        SDL.Keycode.Alpha7 => KeyIdentifier.D7,
        SDL.Keycode.Alpha8 => KeyIdentifier.D8,
        SDL.Keycode.Alpha9 => KeyIdentifier.D9,

        SDL.Keycode.A => KeyIdentifier.A,
        SDL.Keycode.B => KeyIdentifier.B,
        SDL.Keycode.C => KeyIdentifier.C,
        SDL.Keycode.D => KeyIdentifier.D,
        SDL.Keycode.E => KeyIdentifier.E,
        SDL.Keycode.F => KeyIdentifier.F,
        SDL.Keycode.G => KeyIdentifier.G,
        SDL.Keycode.H => KeyIdentifier.H,
        SDL.Keycode.I => KeyIdentifier.I,
        SDL.Keycode.J => KeyIdentifier.J,
        SDL.Keycode.K => KeyIdentifier.K,
        SDL.Keycode.L => KeyIdentifier.L,
        SDL.Keycode.M => KeyIdentifier.M,
        SDL.Keycode.N => KeyIdentifier.N,
        SDL.Keycode.O => KeyIdentifier.O,
        SDL.Keycode.P => KeyIdentifier.P,
        SDL.Keycode.Q => KeyIdentifier.Q,
        SDL.Keycode.R => KeyIdentifier.R,
        SDL.Keycode.S => KeyIdentifier.S,
        SDL.Keycode.T => KeyIdentifier.T,
        SDL.Keycode.U => KeyIdentifier.U,
        SDL.Keycode.V => KeyIdentifier.V,
        SDL.Keycode.W => KeyIdentifier.W,
        SDL.Keycode.X => KeyIdentifier.X,
        SDL.Keycode.Y => KeyIdentifier.Y,
        SDL.Keycode.Z => KeyIdentifier.Z,

        SDL.Keycode.Semicolon => KeyIdentifier.Oem1,
        SDL.Keycode.Equals => KeyIdentifier.OemPlus,
        SDL.Keycode.Comma => KeyIdentifier.OemComma,
        SDL.Keycode.Minus => KeyIdentifier.OemMinus,
        SDL.Keycode.Period => KeyIdentifier.OemPeriod,
        SDL.Keycode.Slash => KeyIdentifier.Oem2,
        SDL.Keycode.Grave => KeyIdentifier.Oem3,
        SDL.Keycode.LeftBracket => KeyIdentifier.Oem4,
        SDL.Keycode.Backslash => KeyIdentifier.Oem5,
        SDL.Keycode.RightBracket => KeyIdentifier.Oem6,
        SDL.Keycode.Apostrophe => KeyIdentifier.Oem7,

        SDL.Keycode.Kp0 => KeyIdentifier.Numpad0,
        SDL.Keycode.Kp1 => KeyIdentifier.Numpad1,
        SDL.Keycode.Kp2 => KeyIdentifier.Numpad2,
        SDL.Keycode.Kp3 => KeyIdentifier.Numpad3,
        SDL.Keycode.Kp4 => KeyIdentifier.Numpad4,
        SDL.Keycode.Kp5 => KeyIdentifier.Numpad5,
        SDL.Keycode.Kp6 => KeyIdentifier.Numpad6,
        SDL.Keycode.Kp7 => KeyIdentifier.Numpad7,
        SDL.Keycode.Kp8 => KeyIdentifier.Numpad8,
        SDL.Keycode.Kp9 => KeyIdentifier.Numpad9,
        SDL.Keycode.KpEnter => KeyIdentifier.NumpadEnter,
        SDL.Keycode.KpMultiply => KeyIdentifier.Multiply,
        SDL.Keycode.KpPlus => KeyIdentifier.Add,
        SDL.Keycode.KpMinus => KeyIdentifier.Subtract,
        SDL.Keycode.KpPeriod => KeyIdentifier.Decimal,
        SDL.Keycode.KpDivide => KeyIdentifier.Divide,

        SDL.Keycode.Backspace => KeyIdentifier.Back,
        SDL.Keycode.Tab => KeyIdentifier.Tab,
        SDL.Keycode.Clear => KeyIdentifier.Clear,
        SDL.Keycode.Return => KeyIdentifier.Return,
        SDL.Keycode.Pause => KeyIdentifier.Pause,
        SDL.Keycode.Capslock => KeyIdentifier.Capital,
        SDL.Keycode.Escape => KeyIdentifier.Escape,
        SDL.Keycode.Pageup => KeyIdentifier.Prior,
        SDL.Keycode.Pagedown => KeyIdentifier.Next,
        SDL.Keycode.End => KeyIdentifier.End,
        SDL.Keycode.Home => KeyIdentifier.Home,
        SDL.Keycode.Left => KeyIdentifier.Left,
        SDL.Keycode.Up => KeyIdentifier.Up,
        SDL.Keycode.Right => KeyIdentifier.Right,
        SDL.Keycode.Down => KeyIdentifier.Down,
        SDL.Keycode.PrintScreen => KeyIdentifier.Snapshot,
        SDL.Keycode.Insert => KeyIdentifier.Insert,
        SDL.Keycode.Delete => KeyIdentifier.Delete,

        SDL.Keycode.LGUI => KeyIdentifier.LWin,
        SDL.Keycode.RGUI => KeyIdentifier.RWin,
        SDL.Keycode.Application => KeyIdentifier.Apps,

        SDL.Keycode.F1 => KeyIdentifier.F1,
        SDL.Keycode.F2 => KeyIdentifier.F2,
        SDL.Keycode.F3 => KeyIdentifier.F3,
        SDL.Keycode.F4 => KeyIdentifier.F4,
        SDL.Keycode.F5 => KeyIdentifier.F5,
        SDL.Keycode.F6 => KeyIdentifier.F6,
        SDL.Keycode.F7 => KeyIdentifier.F7,
        SDL.Keycode.F8 => KeyIdentifier.F8,
        SDL.Keycode.F9 => KeyIdentifier.F9,
        SDL.Keycode.F10 => KeyIdentifier.F10,
        SDL.Keycode.F11 => KeyIdentifier.F11,
        SDL.Keycode.F12 => KeyIdentifier.F12,

        SDL.Keycode.NumLockClear => KeyIdentifier.NumLock,
        SDL.Keycode.ScrollLock => KeyIdentifier.Scroll,

        SDL.Keycode.LShift => KeyIdentifier.LShift,
        SDL.Keycode.RShift => KeyIdentifier.RShift,
        SDL.Keycode.LCtrl => KeyIdentifier.LControl,
        SDL.Keycode.RCtrl => KeyIdentifier.RControl,
        SDL.Keycode.LAlt => KeyIdentifier.LMenu,
        SDL.Keycode.RAlt => KeyIdentifier.RMenu,

        _ => KeyIdentifier.Unknown
    };
}
