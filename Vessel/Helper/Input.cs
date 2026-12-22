using System.Numerics;
using SDL3;

namespace Vessel.Helper;

public static class Input
{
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
    
    private static HashSet<SDL.Keycode> _pressedKeys = new ();
    private static HashSet<SDL.Keycode> _justPressedKeys = new ();
    private static HashSet<SDL.Keycode> _justReleasedKeys = new ();
    public static bool IsKeyPressed(SDL.Keycode key) => _pressedKeys.Contains(key);
    public static bool IsKeyReleased(SDL.Keycode key) => !_pressedKeys.Contains(key);
    public static bool IsKeyJustPressed(SDL.Keycode key) => _justPressedKeys.Contains(key);
    public static bool IsKeyJustReleased(SDL.Keycode key) => _justReleasedKeys.Contains(key);

    private static HashSet<int> _pressedMouseButtons = new ();
    private static HashSet<int> _justPressedMouseButtons = new ();
    private static HashSet<int> _justReleasedMouseButtons = new ();
    public static Vector2 MousePosition { get; private set; }
    public static Vector2 MouseDelta { get; private set; }
    public static Vector2 MouseWheel { get; private set; }
    public static bool IsMouseButtonPressed(int button) => _pressedMouseButtons.Contains(button);
    public static bool IsMouseButtonReleased(int button) => !_pressedMouseButtons.Contains(button);
    public static bool IsMouseButtonJustPressed(int button) => _justPressedMouseButtons.Contains(button);
    public static bool IsMouseButtonJustReleased(int button) => _justReleasedMouseButtons.Contains(button);
    
    private static HashSet<SDL.GamepadButton> _pressedGamepadButtons = new ();
    private static HashSet<SDL.GamepadButton> _justPressedGamepadButtons = new ();
    private static HashSet<SDL.GamepadButton> _justReleasedGamepadButtons = new ();
    public static bool IsGamepadButtonPressed(SDL.GamepadButton button) => _pressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonReleased(SDL.GamepadButton button) => !_pressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonJustPressed(SDL.GamepadButton button) => _justPressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonJustReleased(SDL.GamepadButton button) => _justReleasedGamepadButtons.Contains(button);

    private static readonly Dictionary<SDL.GamepadAxis, float> _gamepadAxes = new();
    private static readonly Dictionary<SDL.GamepadAxis, float> _prevGamepadAxes = new();
    
    public static float GetAxis(string negativeAction, string positiveAction) =>
        GetActionStrength(positiveAction) - GetActionStrength(negativeAction);
    public static Vector2 GetVector(
        string negativeX, string positiveX,
        string negativeY, string positiveY)
    {
        var vec = new Vector2(
            GetAxis(negativeX, positiveX),
            GetAxis(negativeY, positiveY)
        );
        return vec.LengthSquared() > 1f ? Vector2.Normalize(vec) : vec;
    }
    
    private static IntPtr _window;
    private static bool _mouseCaptured;
    public static bool MouseCaptured
    {
        get => 
            _mouseCaptured;
        set
        {
            _mouseCaptured = value;
            MouseDelta = Vector2.Zero;
            if (_window != IntPtr.Zero)
                Assert.SdlCondition(SDL.SetWindowRelativeMouseMode(_window, value));
        }
    }
    
    public static void Reset()
    {
        _justPressedKeys.Clear();
        _justReleasedKeys.Clear();

        _justPressedMouseButtons.Clear();
        _justReleasedMouseButtons.Clear();
        MouseDelta = Vector2.Zero;
        MouseWheel = Vector2.Zero;
        
        _justPressedGamepadButtons.Clear();
        _justReleasedGamepadButtons.Clear();
        
        foreach (var kv in _gamepadAxes)
            _prevGamepadAxes[kv.Key] = kv.Value;
    }
    public static void Update(SDL.Event e)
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
                if (_pressedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button))
                    _justPressedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            case SDL.EventType.GamepadButtonUp:
                if (_pressedGamepadButtons.Remove((SDL.GamepadButton)e.GButton.Button))
                    _justReleasedGamepadButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            
            case SDL.EventType.GamepadAxisMotion:
                float normalized = e.GAxis.Value < 0
                    ? e.GAxis.Value / 32768f
                    : e.GAxis.Value / 32767f;
                _gamepadAxes[(SDL.GamepadAxis)e.GAxis.Axis] = Math.Clamp(normalized, -1f, 1f);
                break;
        }
    }
    
    public enum BindingType { Key, MouseButton, GamepadButton, GamepadAxis }
    public readonly record struct Binding(
        BindingType Type, uint Code,
        float GamepadAxisSign = 1.0f, float GamepadAxisDeadzone = 0.2f)
    {
        public static Binding WithKey(SDL.Keycode key) =>
            new(BindingType.Key, (uint)key);
        public static Binding WithMouseButton(int button) =>
            new(BindingType.MouseButton, (uint)button);
        public static Binding WithGamepadButton(SDL.GamepadButton button) =>
            new(BindingType.GamepadButton, (uint)button);
        public static Binding WithGamepadAxis(SDL.GamepadAxis axis, bool positive, float deadzone = 0.2f) =>
            new(BindingType.GamepadAxis, (uint)axis, positive ? 1f : -1f, deadzone);
    }
    private static readonly Dictionary<string, List<Binding>> _actions = new();
    
    public static void AddAction(string action, params Binding[] bindings)
    {
        if (!_actions.ContainsKey(action))
        {
            var list = new List<Binding>();
            _actions[action] = list;
        }
        
        _actions[action].AddRange(bindings);
    }
    public static void RemoveAction(string action) => _actions.Remove(action);
    
    public static float GetActionStrength(string action)
    {
        if (!_actions.ContainsKey(action)) 
            return 0f;
        
        float maxStrength = 0f;
        foreach (var binding in _actions[action])
        {
            float strength = 0f; 
            switch(binding.Type)
            {
                case BindingType.Key:
                    strength = IsKeyPressed((SDL.Keycode)binding.Code) ? 1f : 0f;
                    break;
                case BindingType.MouseButton:
                    strength = IsMouseButtonPressed((int)binding.Code) ? 1f : 0f;
                    break;
                case BindingType.GamepadButton:
                    strength = IsGamepadButtonPressed((SDL.GamepadButton)binding.Code) ? 1f : 0f;
                    break;
                case BindingType.GamepadAxis:
                    strength = GetGamepadAxisBindingStrength(binding, _gamepadAxes);
                    break;
            }
            
            if (strength > maxStrength) maxStrength = strength;
            if (maxStrength >= 1f) return 1f;
        }
        return maxStrength;
    }
    public static bool IsActionPressed(string action) => GetActionStrength(action) > 0f;
    public static bool IsActionReleased(string action) => !IsActionPressed(action);
    
    public static bool IsActionJustPressed(string action)
    {
        if (!_actions.ContainsKey(action)) 
            return false;
        
        foreach (var binding in _actions[action])
        {
            bool justPressed = false;
            switch(binding.Type)
            {
                case BindingType.Key:
                    justPressed = IsKeyJustPressed((SDL.Keycode)binding.Code);
                    break;
                case BindingType.MouseButton:
                    justPressed = IsMouseButtonJustPressed((int)binding.Code);
                    break;
                case BindingType.GamepadButton:
                    justPressed = IsGamepadButtonJustPressed((SDL.GamepadButton)binding.Code);
                    break;
                case BindingType.GamepadAxis:
                    justPressed = 
                        GetGamepadAxisBindingStrength(binding, _gamepadAxes) > 0f &&
                        GetGamepadAxisBindingStrength(binding, _prevGamepadAxes) <= 0f;
                    break;
            }
            if (justPressed) return true;
        }
        return false;
    }
    public static bool IsActionJustReleased(string action)
    {
        if (!_actions.ContainsKey(action)) 
            return false;
        
        foreach (var binding in _actions[action])
        {
            bool justReleased = false;
            switch(binding.Type)
            {
                case BindingType.Key:
                    justReleased = IsKeyJustReleased((SDL.Keycode)binding.Code);
                    break;
                case BindingType.MouseButton:
                    justReleased = IsMouseButtonJustReleased((int)binding.Code);
                    break;
                case BindingType.GamepadButton:
                    justReleased = IsGamepadButtonJustReleased((SDL.GamepadButton)binding.Code);
                    break;
                case BindingType.GamepadAxis:
                    justReleased =
                        GetGamepadAxisBindingStrength(binding, _gamepadAxes) <= 0f &&
                        GetGamepadAxisBindingStrength(binding, _prevGamepadAxes) > 0f;
                    break;
            }
            if (justReleased) return true;
        }
        return false;
    }
    
    private static float GetGamepadAxisBindingStrength(Binding binding, Dictionary<SDL.GamepadAxis, float> source)
    {
        float raw = source.GetValueOrDefault((SDL.GamepadAxis)binding.Code, 0f);
        float signed = raw * binding.GamepadAxisSign;
        if (signed <= binding.GamepadAxisDeadzone) return 0f;
        return (signed - binding.GamepadAxisDeadzone) / (1f - binding.GamepadAxisDeadzone);
    }
}