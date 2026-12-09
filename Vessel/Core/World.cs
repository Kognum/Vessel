namespace Vessel.Core;

public partial class World
{
    public bool IsPaused { get; set; } = false;
    
    public double DeltaTime;
    public double TargetDeltaTime;
    public double PhysicsDeltaTime;
    
    public double ElapsedTime { get; internal set; }
    public ulong TickCount { get; internal set; }
    
    public float TimeScale { get; set; } = 1.0f;
}