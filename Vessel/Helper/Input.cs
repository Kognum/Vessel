using System.Numerics;
using SDL3;

namespace Vessel.Helper;

public static class Input
{
    private static readonly ReaderWriterLockSlim _lock = new();

    private static HashSet<SDL.Keycode> _pressedKeys = new ();
    private static HashSet<SDL.Keycode> _justPressedKeys = new ();
    private static HashSet<SDL.Keycode> _justReleasedKeys = new ();
    public static bool IsKeyPressed(SDL.Keycode key)
    {
        _lock.EnterReadLock();
        try { return _pressedKeys.Contains(key); }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsKeyReleased(SDL.Keycode key) => !IsKeyPressed(key);
    public static bool IsKeyJustPressed(SDL.Keycode key)
    {
        _lock.EnterReadLock();
        try { return _justPressedKeys.Contains(key); }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsKeyJustReleased(SDL.Keycode key)
    {
        _lock.EnterReadLock();
        try { return _justReleasedKeys.Contains(key); }
        finally { _lock.ExitReadLock(); }
    }
    
    private static HashSet<SDL.GamepadButton> _pressedButtons = new ();
    private static HashSet<SDL.GamepadButton> _justPressedButtons = new ();
    private static HashSet<SDL.GamepadButton> _justReleasedButtons = new ();
    public static bool IsButtonPressed(SDL.GamepadButton button)
    {
        _lock.EnterReadLock();
        try { return _pressedButtons.Contains(button); }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsButtonReleased(SDL.GamepadButton button) => !IsButtonPressed(button);
    public static bool IsButtonJustPressed(SDL.GamepadButton button)
    {
        _lock.EnterReadLock();
        try { return _justPressedButtons.Contains(button); }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsButtonJustReleased(SDL.GamepadButton button)
    {
        _lock.EnterReadLock();
        try { return _justReleasedButtons.Contains(button); }
        finally { _lock.ExitReadLock(); }
    }

    private static readonly Dictionary<SDL.GamepadAxis, float> _axes = new();
    private static readonly Dictionary<SDL.GamepadAxis, float> _prevAxes = new();
    
    public static float GetAxis(string negativeAction, string positiveAction)
    {
        _lock.EnterReadLock();
        try { return GetAxisUnsafe(negativeAction, positiveAction); }
        finally { _lock.ExitReadLock(); }
    }
    public static Vector2 GetVector(
        string negativeX, string positiveX,
        string negativeY, string positiveY)
    {
        Vector2 vec;
        _lock.EnterReadLock();
        try
        {
            vec = new Vector2(
                GetAxisUnsafe(negativeX, positiveX),
                GetAxisUnsafe(negativeY, positiveY)
            );
        }
        finally { _lock.ExitReadLock(); }
        return vec.LengthSquared() > 1f ? Vector2.Normalize(vec) : vec;
    }
    
    public static void Reset()
    {
        _lock.EnterWriteLock();
        try
        {
            _justPressedKeys.Clear();
            _justReleasedKeys.Clear();
            
            _justPressedButtons.Clear();
            _justReleasedButtons.Clear();
            
            foreach (var kv in _axes)
                _prevAxes[kv.Key] = kv.Value;
        }
        finally { _lock.ExitWriteLock(); }
    }
    public static void Update(SDL.Event e)
    {
        _lock.EnterWriteLock();
        try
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
        finally { _lock.ExitWriteLock(); }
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
        _lock.EnterWriteLock();
        try
        {
            if (!_actions.TryGetValue(action, out var list))
            {
                list = new List<InputBinding>();
                _actions[action] = list;
            }
            
            list.AddRange(bindings);
        }
        finally { _lock.ExitWriteLock(); }
    }
    public static void RemoveAction(string action)
    {
        _lock.EnterWriteLock();
        try { _actions.Remove(action); }
        finally { _lock.ExitWriteLock(); }
    }
    
    public static float GetActionStrength(string action)
    {
        _lock.EnterReadLock();
        try { return GetActionStrengthUnsafe(action); }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsActionPressed(string action) => GetActionStrength(action) > 0f;
    public static bool IsActionReleased(string action) => !IsActionPressed(action);
    
    public static bool IsActionJustPressed(string action)
    {
        _lock.EnterReadLock();
        try
        {
            if (!_actions.TryGetValue(action, out var bindings)) 
                return false;
            
            foreach (var binding in bindings)
            {
                bool justPressed = binding.Type switch
                {
                    InputBindingType.Key => _justPressedKeys.Contains((SDL.Keycode)binding.Code),
                    InputBindingType.Button => _justPressedButtons.Contains((SDL.GamepadButton)binding.Code),
                    InputBindingType.Axis =>
                        GetAxisBindingStrength(binding, _axes) > 0f &&
                        GetAxisBindingStrength(binding, _prevAxes) <= 0f,
                    _ => false
                };
                if (justPressed) return true;
            }
            return false;
        }
        finally { _lock.ExitReadLock(); }
    }
    public static bool IsActionJustReleased(string action)
    {
        _lock.EnterReadLock();
        try
        {
            if (!_actions.TryGetValue(action, out var bindings)) 
                return false;
            
            foreach (var binding in bindings)
            {
                bool justReleased = binding.Type switch
                {
                    InputBindingType.Key => _justReleasedKeys.Contains((SDL.Keycode)binding.Code),
                    InputBindingType.Button => _justReleasedButtons.Contains((SDL.GamepadButton)binding.Code),
                    InputBindingType.Axis =>
                        GetAxisBindingStrength(binding, _axes) <= 0f &&
                        GetAxisBindingStrength(binding, _prevAxes) > 0f,
                    _ => false
                };
                if (justReleased) return true;
            }
            return false;
        }
        finally { _lock.ExitReadLock(); }
    }

    private static float GetAxisUnsafe(string negativeAction, string positiveAction) =>
        GetActionStrengthUnsafe(positiveAction) - GetActionStrengthUnsafe(negativeAction);

    private static float GetActionStrengthUnsafe(string action)
    {
        if (!_actions.TryGetValue(action, out var bindings)) 
            return 0f;
        
        float maxStrength = 0f;
        foreach (var binding in bindings)
        {
            float strength = binding.Type switch
            {
                InputBindingType.Key => _pressedKeys.Contains((SDL.Keycode)binding.Code) ? 1f : 0f,
                InputBindingType.Button => _pressedButtons.Contains((SDL.GamepadButton)binding.Code) ? 1f : 0f,
                InputBindingType.Axis => GetAxisBindingStrength(binding, _axes),
                _ => 0f
            };
            
            if (strength > maxStrength) maxStrength = strength;
            if (maxStrength >= 1f) return 1f;
        }
        return maxStrength;
    }
    
    private static float GetAxisBindingStrength(InputBinding binding, Dictionary<SDL.GamepadAxis, float> source)
    {
        float raw = source.GetValueOrDefault((SDL.GamepadAxis)binding.Code, 0f);
        float signed = raw * binding.AxisSign;
        if (signed <= binding.AxisDeadzone) return 0f;
        return (signed - binding.AxisDeadzone) / (1f - binding.AxisDeadzone);
    }
}