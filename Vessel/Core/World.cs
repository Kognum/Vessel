namespace Vessel.Core;

public partial class World
{
    public static bool IsPaused { get; set; } = false;
    
    public static float DeltaTime;
    public static float FixedDeltaTime => 1f / Game.DesiredFps;
    
    public static float ElapsedTime { get; internal set; }
    public static float ElapsedFixedTime { get; internal set; }
    
    public static ulong FrameCount { get; internal set; }
    
    public static float TimeScale { get; set; } = 1.0f;
}