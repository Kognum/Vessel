using System.Numerics;
using SDL3;

namespace Vessel.Helper;

public static class Input
{
    private static HashSet<SDL.Keycode> _pressedKeys = new ();
    private static HashSet<SDL.Keycode> _justPressedKeys = new ();
    private static HashSet<SDL.Keycode> _justReleasedKeys = new ();
    public static bool IsKeyPressed(SDL.Keycode key) => _pressedKeys.Contains(key);
    public static bool IsKeyReleased(SDL.Keycode key) => !_pressedKeys.Contains(key);
    public static bool IsKeyJustPressed(SDL.Keycode key) => _justPressedKeys.Contains(key);
    public static bool IsKeyJustReleased(SDL.Keycode key) => _justReleasedKeys.Contains(key);
    
    private static HashSet<SDL.GamepadButton> _pressedButtons = new ();
    private static HashSet<SDL.GamepadButton> _justPressedButtons = new ();
    private static HashSet<SDL.GamepadButton> _justReleasedButtons = new ();
    public static bool IsButtonPressed(SDL.GamepadButton button) => _pressedButtons.Contains(button);
    public static bool IsButtonReleased(SDL.GamepadButton button) => !_pressedButtons.Contains(button);
    public static bool IsButtonJustPressed(SDL.GamepadButton button) => _justPressedButtons.Contains(button);
    public static bool IsButtonJustReleased(SDL.GamepadButton button) => _justReleasedButtons.Contains(button);

    private static readonly Dictionary<SDL.GamepadAxis, float> _axes = new();
    private static readonly Dictionary<SDL.GamepadAxis, float> _prevAxes = new();
    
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
    
    public static void Reset()
    {
        _justPressedKeys.Clear();
        _justReleasedKeys.Clear();
        
        _justPressedButtons.Clear();
        _justReleasedButtons.Clear();
        
        foreach (var kv in _axes)
            _prevAxes[kv.Key] = kv.Value;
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
            
            case SDL.EventType.GamepadButtonDown:
                if (_pressedButtons.Add((SDL.GamepadButton)e.GButton.Button))
                    _justPressedButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            case SDL.EventType.GamepadButtonUp:
                if (_pressedButtons.Remove((SDL.GamepadButton)e.GButton.Button))
                    _justReleasedButtons.Add((SDL.GamepadButton)e.GButton.Button);
                break;
            
            case SDL.EventType.GamepadAxisMotion:
                float normalized = e.GAxis.Value < 0
                    ? e.GAxis.Value / 32768f
                    : e.GAxis.Value / 32767f;
                _axes[(SDL.GamepadAxis)e.GAxis.Axis] = Math.Clamp(normalized, -1f, 1f);
                break;
        }
    }
    
    public enum InputBindingType { Key, Button, Axis }
    public readonly record struct InputBinding(
        InputBindingType Type, uint Code,
        float AxisSign = 1.0f, float AxisDeadzone = 0.2f)
    {
        public static InputBinding FromKey(SDL.Keycode key) =>
            new(InputBindingType.Key, (uint)key);
        public static InputBinding FromButton(SDL.GamepadButton button) =>
            new(InputBindingType.Button, (uint)button);
        public static InputBinding FromAxis(SDL.GamepadAxis axis, bool positive, float deadzone = 0.2f) =>
            new(InputBindingType.Axis, (uint)axis, positive ? 1f : -1f, deadzone);
    }
    private static readonly Dictionary<string, List<InputBinding>> _actions = new();
    
    public static void AddAction(string action, params InputBinding[] bindings)
    {
        if (!_actions.ContainsKey(action))
        {
            var list = new List<InputBinding>();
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
                case InputBindingType.Key:
                    strength = IsKeyPressed((SDL.Keycode)binding.Code) ? 1f : 0f;
                    break;
                case InputBindingType.Button:
                    strength = IsButtonPressed((SDL.GamepadButton)binding.Code) ? 1f : 0f;
                    break;
                case InputBindingType.Axis:
                    strength = GetAxisBindingStrength(binding, _axes);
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
                case InputBindingType.Key:
                    justPressed = IsKeyJustPressed((SDL.Keycode)binding.Code);
                    break;
                case InputBindingType.Button:
                    justPressed = IsButtonJustPressed((SDL.GamepadButton)binding.Code);
                    break;
                case InputBindingType.Axis:
                    justPressed = 
                        GetAxisBindingStrength(binding, _axes) > 0f &&
                        GetAxisBindingStrength(binding, _prevAxes) <= 0f;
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
                case InputBindingType.Key:
                    justReleased = IsKeyJustReleased((SDL.Keycode)binding.Code);
                    break;
                case InputBindingType.Button:
                    justReleased = IsButtonJustReleased((SDL.GamepadButton)binding.Code);
                    break;
                case InputBindingType.Axis:
                    justReleased =
                        GetAxisBindingStrength(binding, _axes) <= 0f &&
                        GetAxisBindingStrength(binding, _prevAxes) > 0f;
                    break;
            }
            if (justReleased) return true;
        }
        return false;
    }
    
    private static float GetAxisBindingStrength(InputBinding binding, Dictionary<SDL.GamepadAxis, float> source)
    {
        float raw = source.GetValueOrDefault((SDL.GamepadAxis)binding.Code, 0f);
        float signed = raw * binding.AxisSign;
        if (signed <= binding.AxisDeadzone) return 0f;
        return (signed - binding.AxisDeadzone) / (1f - binding.AxisDeadzone);
    }
}