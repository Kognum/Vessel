using SDL3;

namespace Vessel.Servers;

public static partial class InputServer
{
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