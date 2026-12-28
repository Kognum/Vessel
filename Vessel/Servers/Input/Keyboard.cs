using System.Numerics;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers;

public static partial class InputServer
{
    private static HashSet<SDL.Keycode> _pressedKeys = new ();
    private static HashSet<SDL.Keycode> _justPressedKeys = new ();
    private static HashSet<SDL.Keycode> _justReleasedKeys = new ();
    
    public static bool IsKeyPressed(SDL.Keycode key) => _pressedKeys.Contains(key);
    public static bool IsKeyReleased(SDL.Keycode key) => !_pressedKeys.Contains(key);
    public static bool IsKeyJustPressed(SDL.Keycode key) => _justPressedKeys.Contains(key);
    public static bool IsKeyJustReleased(SDL.Keycode key) => _justReleasedKeys.Contains(key);
}