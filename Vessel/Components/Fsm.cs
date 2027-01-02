using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Fsm;

namespace Vessel.Components;

public struct StateMachineComponent : IResettableComponent, IDisposableComponent
{
    public StateMachineGraph? Graph = null;
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;

    public Enum? Current { get; internal set; } = null;
    public double TimeInState { get; internal set; } = 0.0;

    internal StateMachineGraph? ActiveGraph = null;

    public StateMachineComponent() { }

    internal Queue<Enum> PendingEvents = new();
    public void Send(Enum @event) => (PendingEvents ??= new()).Enqueue(@event);

    void IResettableComponent.ResetResources() => ResetResources();
    internal void ResetResources()
    {
        Current = null;
        TimeInState = 0.0;
        ActiveGraph = null;
        PendingEvents = new();
    }
    void IDisposableComponent.DisposeResources(World world, Entity entity) => FsmServer.DisposeFsmResources(world, entity, ref this);
}