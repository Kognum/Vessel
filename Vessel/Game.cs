using Vessel.Core;

namespace Vessel;

public static class Game
{
    public static World CurrentWorld = new ();

    public static int ViewportWidth = 1280;
    public static int ViewportHeight = 720;
    
    public static int DesiredFps = 60;

    public static void Run() { }

    public static void Quit() { }
    
    // Windowing
    // Resources
    // Rendering pipeline
    // Audio
}