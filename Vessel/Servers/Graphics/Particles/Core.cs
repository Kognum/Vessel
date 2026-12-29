using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Graphics;
using Vessel.Servers.Graphics.Particles;
using Efk = Vessel.Effekseer;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private const int MaxParticleInstances = 8192;
    private const int MaxOverlapHandles = 32;

    private sealed class CachedParticleEffect(Efk.Effect native, byte[] dataRef, string rootPath)
    {
        public readonly Efk.Effect Native = native;
        public readonly byte[] DataRef = dataRef;
        public readonly string RootPath = rootPath;
    }

    private sealed class ParticleRuntime
    {
        public readonly List<int> Handles = new();
        public ParticleEffect? LastEffect;
        public Vector3 LastWorldPos;
        public int PeakInstanceCount;
        public bool StoppingRoot;
    }

    private static Efk.Manager? _particleManager;
    private static ParticleRenderer? _particleRenderer;
    private static ParticleFileInterface? _particleFileInterface;
    private static Efk.TextureLoader? _particleTextureLoader;
    private static Efk.ModelLoader? _particleModelLoader;
    private static float _particleTotalTime;
    private static int _nextParticleRuntimeId = 1;

    private static readonly Dictionary<ParticleEffect, CachedParticleEffect> _particleEffectCache = new();
    private static readonly Dictionary<int, ParticleRuntime> _particleRuntimes = new();
    private static readonly HashSet<int> _seenParticleRuntimeIds = new();
    private static readonly List<int> _staleParticleRuntimeIds = new();
    private static readonly Dictionary<Entity, Matrix4x4> _particleWorldMatrixCache = new();
    private static readonly HashSet<Entity> _particleWorldMatrixVisiting = new();
    private static readonly List<(Entity Entity, Action<World, Entity> Callback)> _pendingParticleFinished = new();

    private static void InitializeParticles()
    {
        _particleManager = Efk.Manager.Create(MaxParticleInstances)
            ?? throw new InvalidOperationException("Failed to create Effekseer Manager.");
        _particleManager.CoordinateSystem = Efk.CoordinateSystem.RH;

        _particleFileInterface = new ParticleFileInterface();
        _particleRenderer = new ParticleRenderer(
            Context.Device,
            SDL.GPUTextureFormat.R16G16B16A16Float,
            SDL.GPUTextureFormat.D32Float,
            MaxParticleInstances);
        _particleRenderer.AttachTo(_particleManager);
        _particleRenderer.SetBackground(1, 1, 1);

        _particleTextureLoader = _particleRenderer.CreateTextureLoader(_particleFileInterface);
        _particleModelLoader = _particleRenderer.CreateModelLoader(_particleFileInterface);
        _particleManager.SetTextureLoader(_particleTextureLoader);
        _particleManager.SetModelLoader(_particleModelLoader);

        _particleTotalTime = 0f;
    }

    private static void CleanupParticles()
    {
        DisposeParticleWorldResources();

        foreach (CachedParticleEffect cached in _particleEffectCache.Values)
            cached.Native.Dispose();
        _particleEffectCache.Clear();

        _particleTextureLoader?.Dispose();
        _particleTextureLoader = null;
        _particleModelLoader?.Dispose();
        _particleModelLoader = null;
        _particleFileInterface?.Dispose();
        _particleFileInterface = null;

        _particleRenderer?.Dispose();
        _particleRenderer = null;
        _particleManager?.Dispose();
        _particleManager = null;
    }

    internal static void ResetParticleResources(ref ParticleEmitterComponent component) =>
        component.ResetResources();

    internal static void DisposeParticleResources(ref ParticleEmitterComponent component)
    {
        if (component.RuntimeId != 0 && _particleRuntimes.Remove(component.RuntimeId, out ParticleRuntime? runtime))
            StopAllHandles(runtime, immediate: true);

        component.ResetResources();
    }

    private static void DisposeParticleWorldResources()
    {
        foreach (ParticleRuntime runtime in _particleRuntimes.Values)
            StopAllHandles(runtime, immediate: true);
        _particleRuntimes.Clear();

        var pool = Game.CurrentWorld.GetPool<ParticleEmitterComponent>();
        for (int i = 0; i < pool.Count; i++)
            pool.Dense[i].ResetResources();

        _seenParticleRuntimeIds.Clear();
        _staleParticleRuntimeIds.Clear();
        _particleWorldMatrixCache.Clear();
        _particleWorldMatrixVisiting.Clear();
        _pendingParticleFinished.Clear();
        _particleDirectLights.Clear();
        _particleGiOnlyLights.Clear();
        _particleTransparentItems.Clear();
    }

    private static void FlushParticlePendingReleases() =>
        _particleRenderer?.FlushPendingReleases();

    internal static void UpdateParticles(double deltaTime)
    {
        if (_particleManager == null || _particleRenderer == null)
            return;

        _seenParticleRuntimeIds.Clear();
        _staleParticleRuntimeIds.Clear();
        _particleWorldMatrixCache.Clear();
        _particleWorldMatrixVisiting.Clear();
        _pendingParticleFinished.Clear();

        var world = Game.CurrentWorld;
        var pool = world.GetPool<ParticleEmitterComponent>();

        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref ParticleEmitterComponent emitter = ref pool.Dense[i];
            ParticleRuntime runtime = GetOrCreateParticleRuntime(ref emitter.RuntimeId);
            _seenParticleRuntimeIds.Add(emitter.RuntimeId);

            bool shouldProcess = ShouldProcessParticles(emitter.ProcessMode, world.IsPaused);
            bool effectivePaused = emitter.Paused || !shouldProcess;

            bool hadHandlesBeforePrune = runtime.Handles.Count > 0;
            PruneDeadHandles(runtime);

            if (!ReferenceEquals(runtime.LastEffect, emitter.Effect))
            {
                if (!emitter.AllowOverlap)
                    StopAllHandles(runtime, immediate: true);
                runtime.LastEffect = emitter.Effect;
                runtime.PeakInstanceCount = 0;
                runtime.StoppingRoot = false;
            }

            bool explicitImmediateStop = emitter.StopRequested;
            if (emitter.StopRequested)
            {
                StopAllHandles(runtime, immediate: true);
                emitter.StopRequested = false;
                emitter.StopRootRequested = false;
                emitter.PlayRequested = false;
                emitter.Playing = false;
                runtime.StoppingRoot = false;
                runtime.PeakInstanceCount = 0;
                continue;
            }

            if (emitter.StopRootRequested)
            {
                StopAllHandles(runtime, immediate: false);
                emitter.StopRootRequested = false;
                emitter.PlayRequested = false;
                emitter.Playing = false;
                runtime.StoppingRoot = runtime.Handles.Count > 0;
            }
            else if (!emitter.Playing && runtime.Handles.Count > 0 && !emitter.PlayRequested && !runtime.StoppingRoot)
            {
                StopAllHandles(runtime, immediate: true);
                runtime.PeakInstanceCount = 0;
                continue;
            }

            Matrix4x4 worldMatrix = TransformComponent.GetWorldMatrix(world, entity, _particleWorldMatrixCache, _particleWorldMatrixVisiting);
            runtime.LastWorldPos = worldMatrix.Translation;

            if (emitter.Autoplay && !emitter.AutoplayConsumed && shouldProcess && emitter.Effect != null)
            {
                emitter.AutoplayConsumed = true;
                emitter.PlayRequested = true;
            }

            if (emitter.Playing && runtime.Handles.Count == 0 && !emitter.PlayRequested && shouldProcess && emitter.Effect != null &&
                (!hadHandlesBeforePrune || emitter.Loop))
            {
                emitter.PlayRequested = true;
            }

            if (emitter.PlayRequested)
            {
                emitter.PlayRequested = false;
                if (emitter.Effect != null && TryGetOrCreateNativeEffect(emitter.Effect, out Efk.Effect? nativeEffect) && nativeEffect != null)
                {
                    if (!emitter.AllowOverlap)
                        StopAllHandles(runtime, immediate: true);
                    else if (runtime.Handles.Count >= MaxOverlapHandles)
                        StealOldestHandle(runtime);

                    int handle = _particleManager.Play(nativeEffect, worldMatrix.Translation);
                    if (handle >= 0)
                    {
                        _particleManager.SetMatrix(handle, Efk.Matrix43.FromMatrix4x4(worldMatrix));
                        runtime.Handles.Add(handle);
                        runtime.StoppingRoot = false;
                    }
                }
            }

            Efk.Color efkColor = ToEfkColor(emitter.Color);
            Efk.Matrix43 efkMatrix = Efk.Matrix43.FromMatrix4x4(worldMatrix);
            float speed = MathF.Max(0f, emitter.Speed);
            byte triggers = emitter.PendingTriggers;
            emitter.PendingTriggers = 0;

            for (int hIdx = 0; hIdx < runtime.Handles.Count; hIdx++)
            {
                int handle = runtime.Handles[hIdx];
                if (emitter.FollowTransform)
                    _particleManager.SetMatrix(handle, efkMatrix);

                _particleManager.SetSpeed(handle, speed);
                _particleManager.SetPaused(handle, effectivePaused);
                _particleManager.SetShown(handle, emitter.Visible);
                _particleManager.SetAllColor(handle, efkColor);
                _particleManager.SetDynamicInput(handle, 0, emitter.DynamicInputs.X);
                _particleManager.SetDynamicInput(handle, 1, emitter.DynamicInputs.Y);
                _particleManager.SetDynamicInput(handle, 2, emitter.DynamicInputs.Z);
                _particleManager.SetDynamicInput(handle, 3, emitter.DynamicInputs.W);

                if (emitter.TargetLocation.HasValue)
                    _particleManager.SetTargetLocation(handle, emitter.TargetLocation.Value);

                if (triggers != 0)
                {
                    for (int t = 0; t < 4; t++)
                    {
                        if ((triggers & (1 << t)) != 0)
                            _particleManager.SendTrigger(handle, t);
                    }
                }
            }

            if (runtime.Handles.Count > 0)
            {
                emitter.Playing = !runtime.StoppingRoot;
            }
            else
            {
                runtime.PeakInstanceCount = 0;
                runtime.StoppingRoot = false;
                emitter.Playing = false;

                if (hadHandlesBeforePrune && !explicitImmediateStop && emitter.OnFinished != null)
                    _pendingParticleFinished.Add((entity, emitter.OnFinished));
            }
        }

        foreach (int id in _particleRuntimes.Keys)
        {
            if (!_seenParticleRuntimeIds.Contains(id))
                _staleParticleRuntimeIds.Add(id);
        }

        for (int i = 0; i < _staleParticleRuntimeIds.Count; i++)
        {
            int id = _staleParticleRuntimeIds[i];
            if (_particleRuntimes.Remove(id, out ParticleRuntime? stale))
                StopAllHandles(stale, immediate: true);
        }

        float deltaFrames = (float)(deltaTime * 60.0);
        if (deltaFrames > 0f)
        {
            _particleTotalTime += (float)deltaTime;
            _particleManager.Update(deltaFrames);
        }

        for (int i = 0; i < _pendingParticleFinished.Count; i++)
        {
            var (entity, callback) = _pendingParticleFinished[i];
            if (world.IsAlive(entity))
                callback(world, entity);
        }
    }

    private static bool TryGetOrCreateNativeEffect(ParticleEffect effect, out Efk.Effect? nativeEffect)
    {
        nativeEffect = null;
        if (_particleManager == null || _particleRenderer == null || _particleFileInterface == null || effect.Data.Length == 0)
            return false;

        if (_particleEffectCache.TryGetValue(effect, out CachedParticleEffect? cached))
        {
            if (ReferenceEquals(cached.DataRef, effect.Data) &&
                string.Equals(cached.RootPath, effect.RootPath, StringComparison.Ordinal))
            {
                nativeEffect = cached.Native;
                return true;
            }

            cached.Native.Dispose();
            _particleEffectCache.Remove(effect);
        }

        string prevRoot = _particleFileInterface.ActiveRootPath;
        _particleFileInterface.ActiveRootPath = effect.RootPath;
        Efk.Effect? created;
        try
        {
            created = Efk.Effect.Create(_particleManager, effect.Data, 1f, null);
        }
        finally
        {
            _particleFileInterface.ActiveRootPath = prevRoot;
        }

        if (created == null)
            return false;

        Vector3 fluxSum = Vector3.Zero;
        int fluxCount = 0;
        int colorCount = created.ColorImageCount;
        for (int i = 0; i < colorCount; i++)
        {
            using Efk.Texture? tex = created.GetColorImage(i);
            if (tex != null && _particleRenderer.TryGetTextureFlux(tex.UserHandle, out Vector3 texFlux))
            {
                fluxSum += texFlux;
                fluxCount++;
            }
        }

        effect.PreintegratedFlux = fluxCount > 0 ? fluxSum / fluxCount : Vector3.One;
        effect.HasEmissiveFlux = true;

        _particleEffectCache[effect] = new CachedParticleEffect(created, effect.Data, effect.RootPath);
        nativeEffect = created;
        return true;
    }

    private static ParticleRuntime GetOrCreateParticleRuntime(ref int runtimeId)
    {
        if (runtimeId != 0 && _particleRuntimes.TryGetValue(runtimeId, out ParticleRuntime? existing))
            return existing;

        runtimeId = _nextParticleRuntimeId++;
        var runtime = new ParticleRuntime();
        _particleRuntimes[runtimeId] = runtime;
        return runtime;
    }

    private static void PruneDeadHandles(ParticleRuntime runtime)
    {
        if (_particleManager == null)
            return;

        for (int i = runtime.Handles.Count - 1; i >= 0; i--)
        {
            if (!_particleManager.Exists(runtime.Handles[i]))
                runtime.Handles.RemoveAt(i);
        }
    }

    private static void StopAllHandles(ParticleRuntime runtime, bool immediate)
    {
        if (_particleManager == null)
        {
            if (immediate)
                runtime.Handles.Clear();
            return;
        }

        for (int i = 0; i < runtime.Handles.Count; i++)
        {
            int handle = runtime.Handles[i];
            if (immediate)
                _particleManager.StopEffect(handle);
            else
                _particleManager.StopRoot(handle);
        }

        if (immediate)
            runtime.Handles.Clear();
    }

    private static void StealOldestHandle(ParticleRuntime runtime)
    {
        if (_particleManager == null || runtime.Handles.Count == 0)
            return;

        _particleManager.StopEffect(runtime.Handles[0]);
        runtime.Handles.RemoveAt(0);
    }

    private static Efk.Color ToEfkColor(Vector4 color) => new(
        (byte)Math.Clamp((int)MathF.Round(color.X * 255f), 0, 255),
        (byte)Math.Clamp((int)MathF.Round(color.Y * 255f), 0, 255),
        (byte)Math.Clamp((int)MathF.Round(color.Z * 255f), 0, 255),
        (byte)Math.Clamp((int)MathF.Round(color.W * 255f), 0, 255));

    private static bool ShouldProcessParticles(ProcessMode mode, bool isPaused) => mode switch
    {
        ProcessMode.Always => true,
        ProcessMode.WhenPaused => isPaused,
        ProcessMode.WhenPlaying => !isPaused,
        _ => false
    };
}
