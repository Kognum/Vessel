namespace Vessel.Core;

public enum CallbackType
{
    Startup, 
    Update, 
    FixedUpdate
}

public partial class World
{
    private readonly Lock _systemsLock = new();
    private readonly Dictionary<CallbackType, List<Action<World>>> _systems = new()
    {
        [CallbackType.Startup] = new(),
        [CallbackType.Update] = new(),
        [CallbackType.FixedUpdate] = new()
    };
    
    public void AddSystem(Action<World> system, CallbackType at)
    {
        using (_systemsLock.EnterScope())
            _systems[at].Add(system);
    }

    public void RemoveSystem(Action<World> system)
    {
        using (_systemsLock.EnterScope())
        {
            foreach (var list in _systems.Values)
                list.Remove(system);
        }
    }

    public void RunSystems(CallbackType at)
    {
        Action<World>[] snapshot;
        using (_systemsLock.EnterScope())
        {
            var list = _systems[at];
            if (list.Count == 0) return;
            snapshot = list.ToArray();
        }

        for (int i = 0; i < snapshot.Length; i++)
            snapshot[i](this);
    }
}
