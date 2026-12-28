using System.Numerics;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers;

public static partial class InputServer
{
    private static HashSet<int> _pressedMouseButtons = new ();
    private static HashSet<int> _justPressedMouseButtons = new ();
    private static HashSet<int> _justReleasedMouseButtons = new ();
    public static Vector2 MousePosition { get; private set; }
    public static Vector2 MouseDelta { get; private set; }
    public static Vector2 MouseWheel { get; private set; }
    
    private static bool _mouseCaptured;
    public static bool MouseCaptured
    {
        get => _mouseCaptured;
        set
        {
            _mouseCaptured = value;
            MouseDelta = Vector2.Zero;
            if (_window != IntPtr.Zero)
                Assert.SdlCondition(SDL.SetWindowRelativeMouseMode(_window, value));
        }
    }
    
    public static bool IsMouseButtonPressed(int button) => _pressedMouseButtons.Contains(button);
    public static bool IsMouseButtonReleased(int button) => !_pressedMouseButtons.Contains(button);
    public static bool IsMouseButtonJustPressed(int button) => _justPressedMouseButtons.Contains(button);
    public static bool IsMouseButtonJustReleased(int button) => _justReleasedMouseButtons.Contains(button);
}