// Inspirado em como o entt e o flecs funcionam, feio porem
// performa bem, talvez unificar queries em um tipo só com arrays,
// mas por enquanto funciona. 

// TODO Add a minimum threshold and consider range partitioning for ParallelForEach with large entity count.

namespace Vessel.Core;

public delegate void QueryAction<T>(Entity entity, ref T component) 
    where T : struct;

public delegate void QueryAction<T1, T2>(Entity entity, ref T1 c1, ref T2 c2) 
    where T1 : struct 
    where T2 : struct;

public delegate void QueryAction<T1, T2, T3>(Entity entity, ref T1 c1, ref T2 c2, ref T3 c3) 
    where T1 : struct 
    where T2 : struct 
    where T3 : struct;

public partial class World
{
    public Query<T> Query<T>() where T : struct =>
        new(GetPool<T>());

    public Query<T1, T2> Query<T1, T2>() 
        where T1 : struct 
        where T2 : struct =>
        new(GetPool<T1>(), GetPool<T2>());

    public Query<T1, T2, T3> Query<T1, T2, T3>() 
        where T1 : struct 
        where T2 : struct 
        where T3 : struct =>
        new(GetPool<T1>(), GetPool<T2>(), GetPool<T3>());
}

public readonly ref struct Query<T> where T : struct
{
    private readonly ComponentPool<T> _pool;

    public Query(ComponentPool<T> pool) =>
        _pool = pool;

    public void ForEach(QueryAction<T> callback)
    {
        int count = _pool.Count;
        for (int i = 0; i < count; i++)
            callback(_pool.DenseToEntity[i], ref _pool.Dense[i]);
    }

    public void ParallelForEach(QueryAction<T> callback)
    {
        var pool = _pool;
        int count = pool.Count;
        Parallel.For(0, count, i =>
        {
            callback(pool.DenseToEntity[i], ref pool.Dense[i]);
        });
    }
}

public readonly ref struct Query<T1, T2> 
    where T1 : struct 
    where T2 : struct
{
    private readonly ComponentPool<T1> _pool1;
    private readonly ComponentPool<T2> _pool2;

    public Query(ComponentPool<T1> p1, ComponentPool<T2> p2)
    {
        _pool1 = p1;
        _pool2 = p2;
    }

    public void ForEach(QueryAction<T1, T2> callback)
    {
        if (_pool1.Count <= _pool2.Count)
        {
            int count = _pool1.Count;
            for (int i = 0; i < count; i++)
            {
                Entity entity = _pool1.DenseToEntity[i];
                if (_pool2.HasComponent(entity))
                    callback(entity, ref _pool1.Dense[i], ref _pool2.GetComponent(entity));
            }
        }
        else
        {
            int count = _pool2.Count;
            for (int i = 0; i < count; i++)
            {
                Entity entity = _pool2.DenseToEntity[i];
                if (_pool1.HasComponent(entity))
                    callback(entity, ref _pool1.GetComponent(entity), ref _pool2.Dense[i]);
            }
        }
    }

    public void ParallelForEach(QueryAction<T1, T2> callback)
    {
        var pool1 = _pool1;
        var pool2 = _pool2;

        if (pool1.Count <= pool2.Count)
            Parallel.For(0, pool1.Count, i =>
            {
                Entity entity = pool1.DenseToEntity[i];
                if (pool2.HasComponent(entity))
                    callback(entity, ref pool1.Dense[i], ref pool2.GetComponent(entity));
            });
        else
            Parallel.For(0, pool2.Count, i =>
            {
                Entity entity = pool2.DenseToEntity[i];
                if (pool1.HasComponent(entity))
                    callback(entity, ref pool1.GetComponent(entity), ref pool2.Dense[i]);
            });
    }
}

public readonly ref struct Query<T1, T2, T3>
    where T1 : struct
    where T2 : struct
    where T3 : struct
{
    private readonly ComponentPool<T1> _pool1;
    private readonly ComponentPool<T2> _pool2;
    private readonly ComponentPool<T3> _pool3;

    public Query(ComponentPool<T1> p1, ComponentPool<T2> p2, ComponentPool<T3> p3)
    {
        _pool1 = p1;
        _pool2 = p2;
        _pool3 = p3;
    }

    public void ForEach(QueryAction<T1, T2, T3> callback)
    {
        if (_pool1.Count <= _pool2.Count && _pool1.Count <= _pool3.Count)
        {
            int count = _pool1.Count;
            for (int i = 0; i < count; i++)
            {
                Entity entity = _pool1.DenseToEntity[i];
                if (_pool2.HasComponent(entity) && _pool3.HasComponent(entity))
                    callback(entity, ref _pool1.Dense[i], ref _pool2.GetComponent(entity), ref _pool3.GetComponent(entity));
            }
        }
        else if (_pool2.Count <= _pool1.Count && _pool2.Count <= _pool3.Count)
        {
            int count = _pool2.Count;
            for (int i = 0; i < count; i++)
            {
                Entity entity = _pool2.DenseToEntity[i];
                if (_pool1.HasComponent(entity) && _pool3.HasComponent(entity))
                    callback(entity, ref _pool1.GetComponent(entity), ref _pool2.Dense[i], ref _pool3.GetComponent(entity));
            }
        }
        else
        {
            int count = _pool3.Count;
            for (int i = 0; i < count; i++)
            {
                Entity entity = _pool3.DenseToEntity[i];
                if (_pool1.HasComponent(entity) && _pool2.HasComponent(entity))
                    callback(entity, ref _pool1.GetComponent(entity), ref _pool2.GetComponent(entity), ref _pool3.Dense[i]);
            }
        }
    }

    public void ParallelForEach(QueryAction<T1, T2, T3> callback)
    {
        var pool1 = _pool1;
        var pool2 = _pool2;
        var pool3 = _pool3;

        if (pool1.Count <= pool2.Count && pool1.Count <= pool3.Count)
            Parallel.For(0, pool1.Count, i =>
            {
                Entity entity = pool1.DenseToEntity[i];
                if (pool2.HasComponent(entity) && pool3.HasComponent(entity))
                    callback(entity, ref pool1.Dense[i], ref pool2.GetComponent(entity), ref pool3.GetComponent(entity));
            });
        else if (pool2.Count <= pool1.Count && pool2.Count <= pool3.Count)
            Parallel.For(0, pool2.Count, i =>
            {
                Entity entity = pool2.DenseToEntity[i];
                if (pool1.HasComponent(entity) && pool3.HasComponent(entity))
                    callback(entity, ref pool1.GetComponent(entity), ref pool2.Dense[i], ref pool3.GetComponent(entity));
            });
        else
            Parallel.For(0, pool3.Count, i =>
            {
                Entity entity = pool3.DenseToEntity[i];
                if (pool1.HasComponent(entity) && pool2.HasComponent(entity))
                    callback(entity, ref pool1.GetComponent(entity), ref pool2.GetComponent(entity), ref pool3.Dense[i]);
            });
    }
}