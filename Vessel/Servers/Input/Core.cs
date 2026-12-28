using System.Numerics;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers;

public static partial class InputServer
{
    private static IntPtr _window;
    internal static void Initialize(IntPtr window)
    {
        _window = window;
        if (_mouseCaptured)
            Assert.SdlCondition(SDL.SetWindowRelativeMouseMode(_window, true));
    }
    internal static void Cleanup()
    {
        _window = IntPtr.Zero;
    }
    
    public static void Step()
    {
        _justPressedKeys.Clear();
        _justReleasedKeys.Clear();

        _justPressedMouseButtons.Clear();
        _justReleasedMouseButtons.Clear();
        MouseDelta = Vector2.Zero;
        MouseWheel = Vector2.Zero;
        
        JustPressedGamepadButtons.Clear();
        JustReleasedGamepadButtons.Clear();
        
        foreach (var kv in _gamepadAxes)
            _prevGamepadAxes[kv.Key] = kv.Value;
    }
    public static void ProcessEvent(SDL.Event e)
    {
        switch ((SDL.EventType)e.Type)
        {
            case SDL.EventType.KeyDown:
                if (!e.Key.Repeat && _pressedKeys.Add(e.Key.Key))
                    _justPressedKeys.Add(e.Key.Key);
                break;
            case SDL.EventType.KeyUp:
                if (_pressedKeys.Remove(e.Key.Key))
                    _justReleasedKeys.Add(e.Key.Key);
                break;

            case SDL.EventType.MouseMotion:
                MousePosition = new Vector2(e.Motion.X, e.Motion.Y);
                MouseDelta += new Vector2(e.Motion.XRel, e.Motion.YRel);
                break;
            case SDL.EventType.MouseButtonDown:
                if (_pressedMouseButtons.Add(e.Button.Button))
                    _justPressedMouseButtons.Add(e.Button.Button);
                break;
            case SDL.EventType.MouseButtonUp:
                if (_pressedMouseButtons.Remove(e.Button.Button))
                    _justReleasedMouseButtons.Add(e.Button.Button);
                break;
            case SDL.EventType.MouseWheel:
                MouseWheel += new Vector2(e.Wheel.X, e.Wheel.Y);
                break;
            
            case SDL.EventType.GamepadButtonDown:
                if (PressedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button))
                    JustPressedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            case SDL.EventType.GamepadButtonUp:
                if (PressedGamepadButtons.Remove((SDL.GamepadButton)e.GButton.Button))
                    JustReleasedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            
            case SDL.EventType.GamepadAxisMotion:
                float normalized = e.GAxis.Value < 0
                    ? e.GAxis.Value / 32768f
                    : e.GAxis.Value / 32767f;
                _gamepadAxes[(SDL.GamepadAxis)e.GAxis.Axis] = Math.Clamp(normalized, -1f, 1f);
                break;
        }
    }
}