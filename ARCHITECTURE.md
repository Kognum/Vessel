# Architecture Overview

### Entity Spawning

#### 
```csharp
// Path A: Declarative (For scene startups, level setups, and UI)
world.AddEntity(
	called: String,
	withComponents: struct[] = [], 
	withChildren: Entity[] = [],
	asChildOf: Entity = null,
	whileProcessing: ProcessMode
)

// Path B: Imperative (For high-Throughput, like bullets, particles)
Entity bullet = world.AddRawEntity();
world.addComponent(in velocity, to: bullet);

////

world.AddEntity(
    called: "Player",
    withComponents: [
        new Position(0, 0, 0),
        new Velocity(0, 5, 0)
    ],
    withChildren: [
        world.AddEntity(
            called: "Weapon",
            withComponents: [new LocalTransform(0, 1, 0)]
        )
    ],
    whileProcessing: ProcessMode.WhenPlaying
);
```

### System Registration
```csharp
world.AddSystem(
	system: Action<World>
	at: CallbackType,
)

////

world.AddSystem(MovementSystem, at: CallbackType.Update);
world.AddSystem(PhysicsStep, at: CallbackType.FixedUpdate);
```

### Process Modes & Callbacks
```csharp
enum ProcessMode { WhenPlaying, WhenPaused, Always, Never }
enum CallbackType { Startup, Update, FixedUpdate }
```

---

## Core Data Structures

### Entity Definition
```csharp
using Entity = System.Int32;
```

### Component Sparse Set

```csharp
class ComponentPool<T> where T : struct
{
    public T[] Dense;              // Packed contiguous component data (SIMD friendly)
    public Entity[] DenseToEntity; // Dense index -> Entity ID
    public int Count { get; private set; }

    private int[] _sparse;         // Entity ID -> Dense index (-1 if absent)

    public void AddComponent(in T component, Entity to);
    public ref T GetComponent(Entity of);
    public bool HasComponent(Entity of);
    public void RemoveComponent(Entity of); // Swap-and-pop
}
```

### Systems & Queries

Zero-allocation stack queries with direct component references:

```csharp
void MovementSystem(World world)
{
    // Multi-threaded loop (Parallel.For) over dense contiguous arrays:
    // Ideal for: high entity counts (>500), pure math, physics, particles, skinning
    world.Query<Position, Velocity>().ParallelForEach((Entity e, ref Position pos, ref Velocity vel) =>
    {
        pos.X += vel.X * world.DeltaTime;
        pos.Y += vel.Y * world.DeltaTime;
    });
}

void DamageSystem(World world)
{
    // Single-threaded loop:
    // Ideal for: low entity counts, structural changes (destroy/spawn), events, audio/GPU calls
    world.Query<Health>().ForEach((Entity e, ref Health hp) =>
    {
        if (hp.Current <= 0)
            world.RemoveEntity(e);
    });
}
```

### World Structure
```csharp
class World
{
    private readonly Dictionary<Type, IComponentPool> _componentPools;
    private readonly Dictionary<CallbackType, List<Action<World>>> _systems;
    private readonly Stack<Entity> _freeEntities = new();
    private Entity _nextEntity = 0;

    // Entity Management
    Entity AddEntity(...);
    Entity AddRawEntity();
    void RemoveEntity(Entity entity);
    Entity FindEntity(string called);
    Entity? FindEntityOrNull(string called);

    // Component Management
    ComponentPool<T> GetPool<T>() where T : struct;
    IComponentPool GetPool(Type type);
    void AddComponent<T>(Entity to, in T component) where T : struct;
    ref T GetComponent<T>(Entity of) where T : struct;
    bool HasComponent<T>(Entity of) where T : struct;
    void RemoveComponent<T>(Entity of) where T : struct;
    
    // System Management
    void AddSystem(Action<World> system, CallbackType at);
    void RemoveSystem(Action<World> system);
    void RunSystems(CallbackType at);

    // Zero-Allocation Queries
    Query<T> Query<T>() where T : struct;
    Query<T1, T2> Query<T1, T2>() where T1 : struct where T2 : struct;
    Query<T1, T2, T3> Query<T1, T2, T3>() where T1 : struct where T2 : struct where T3 : struct;
}
```

### Static Engine Runner
```csharp
static class Game
{
    static World CurrentWorld;

    static void Run();
    static void Quit();

    // Windowing
    // Rendering pipeline
    // Audio
}
```

## Standards

### Hierarchy Component
```csharp
struct HierarchyComponent
{
    public string Name;
    public Entity Parent;
    public Entity FirstChild;
    public Entity NextSibling;
}
```

### Script Component
```csharp
// NOTE: use only for level events, dialogue triggers, cinematics and alike, for everything else use tags.
struct ScriptComponent
{
    public Action? OnReady;
    public Action<float>? OnUpdate;
    public Action<float>? OnFixedUpdate;
}
```