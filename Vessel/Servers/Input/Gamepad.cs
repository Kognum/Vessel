using SDL3;

namespace Vessel.Servers;

public static partial class InputServer
{
    internal static HashSet<SDL.GamepadButton> PressedGamepadButtons = new ();
    internal static HashSet<SDL.GamepadButton> JustPressedGamepadButtons = new ();
    internal static HashSet<SDL.GamepadButton> JustReleasedGamepadButtons = new ();
    
    private static readonly Dictionary<SDL.GamepadAxis, float> _gamepadAxes = new();
    private static readonly Dictionary<SDL.GamepadAxis, float> _prevGamepadAxes = new();
    
    public static bool IsGamepadButtonPressed(SDL.GamepadButton button) => InputServer.PressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonReleased(SDL.GamepadButton button) => !InputServer.PressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonJustPressed(SDL.GamepadButton button) => InputServer.JustPressedGamepadButtons.Contains(button);
    public static bool IsGamepadButtonJustReleased(SDL.GamepadButton button) => InputServer.JustReleasedGamepadButtons.Contains(button);
}