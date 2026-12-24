using Environment = Vessel.Servers.Graphics.Environment;

namespace Vessel.Core;

public partial class World
{
    public bool IsPaused = false;
    public bool IsReady { get; internal set; } = false;
    
    public double DeltaTime  { get; internal set; } 
    public double TargetDeltaTime  { get; internal set; } 
    public double PhysicsDeltaTime  { get; internal set; } 
    
    public ulong TickCount { get; internal set; } 
    
    public double ElapsedTime { get; internal set; }
    public float TimeScale = 1.0f;

    public Environment Environment = new ();
    public string? SourcePath { get; internal set; }
#if DEBUG
    internal object? ImportSnapshot;
#endif
}