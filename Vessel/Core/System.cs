namespace Vessel.Core;

public enum CallbackType
{
    Startup, 
    Update, 
    PhysicsUpdate,
    Input,
    Draw
}

public partial class World
{
    private readonly Dictionary<CallbackType, List<Action<World>>> _systems = new()
    {
        [CallbackType.Startup] = new(),
        [CallbackType.Update] = new(),
        [CallbackType.PhysicsUpdate] = new(),
        [CallbackType.Input] = new (),
        [CallbackType.Draw] = new ()
    };
    
    public void AddSystem(Action<World> system, CallbackType at) =>
        _systems[at].Add(system);

    public void RemoveSystem(Action<World> system)
    {
        foreach (var list in _systems.Values)
            list.Remove(system);
    }

    public void RunSystems(CallbackType at)
    {
        var list = _systems[at];
        for (int i = 0; i < list.Count; i++)
            list[i](this);
    }
}
