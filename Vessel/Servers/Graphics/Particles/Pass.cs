using System.Numerics;
using Vessel.Components;
using Efk = Vessel.Effekseer;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private struct ParticleTransparentItem
    {
        public int Handle;
        public int CmdStart;
        public int CmdCount;
    }

    private static readonly List<GpuLight> _particleDirectLights = new();
    private static readonly List<GpuLight> _particleGiOnlyLights = new();
    private static readonly List<ParticleTransparentItem> _particleTransparentItems = new();

    private static void AppendParticleLights(ref GpuLightArray lights, ref uint directLightCount, out uint giLightCount)
    {
        giLightCount = directLightCount;
        if (_particleManager == null)
            return;

        _particleDirectLights.Clear();
        _particleGiOnlyLights.Clear();

        var pool = Game.CurrentWorld.GetPool<ParticleEmitterComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly ParticleEmitterComponent emitter = ref pool.Dense[i];
            if (!emitter.Visible || emitter.LightIntensity <= 0f || emitter.RuntimeId == 0)
                continue;

            if (!_particleRuntimes.TryGetValue(emitter.RuntimeId, out ParticleRuntime? runtime) || runtime.Handles.Count == 0)
                continue;

            Vector3 centroid = Vector3.Zero;
            int liveCount = 0;
            int totalInstances = 0;

            for (int hIdx = 0; hIdx < runtime.Handles.Count; hIdx++)
            {
                int handle = runtime.Handles[hIdx];
                if (!_particleManager.Exists(handle))
                    continue;

                centroid += _particleManager.GetLocation(handle);
                totalInstances += _particleManager.GetInstanceCount(handle);
                liveCount++;
            }

            if (liveCount == 0 || totalInstances <= 0)
                continue;

            centroid = liveCount > 0 ? centroid / liveCount : runtime.LastWorldPos;
            runtime.PeakInstanceCount = Math.Max(runtime.PeakInstanceCount, totalInstances);
            float densityScale = Math.Clamp(totalInstances / MathF.Max(1f, runtime.PeakInstanceCount), 0.1f, 1f);

            Vector3 baseFlux = emitter.Effect?.HasEmissiveFlux == true
                ? emitter.Effect.PreintegratedFlux
                : Vector3.One;
            Vector3 colorIntensity = baseFlux
                * emitter.LightColorTint
                * new Vector3(emitter.Color.X, emitter.Color.Y, emitter.Color.Z)
                * (emitter.LightIntensity * Math.Clamp(emitter.Color.W, 0f, 1f) * densityScale);

            if (colorIntensity.LengthSquared() <= 1e-8f)
                continue;

            var gpuLight = new GpuLight
            {
                PositionRange = new Vector4(centroid, MathF.Max(0.1f, emitter.LightRange)),
                DirectionCosOuter = Vector4.Zero,
                ColorIntensity = new Vector4(colorIntensity, emitter.LightAttenuation),
                Type = (uint)LightType.Point,
                CosInner = 0f,
                ShadowIndex = -1,
                ShadowBias = 0f,
            };

            if (emitter.LightDirectAndGi)
                _particleDirectLights.Add(gpuLight);
            else
                _particleGiOnlyLights.Add(gpuLight);
        }

        for (int i = 0; i < _particleDirectLights.Count && directLightCount < MaxLights; i++)
            lights[(int)directLightCount++] = _particleDirectLights[i];

        giLightCount = directLightCount;
        for (int i = 0; i < _particleGiOnlyLights.Count && giLightCount < MaxLights; i++)
            lights[(int)giLightCount++] = _particleGiOnlyLights[i];
    }

    private static bool CollectParticleTransparentItems(Vector3 cameraPos, List<TransparentSortEntry> sortQueue)
    {
        _particleTransparentItems.Clear();
        if (_particleManager == null || _particleRenderer == null)
            return false;

        var pool = Game.CurrentWorld.GetPool<ParticleEmitterComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly ParticleEmitterComponent emitter = ref pool.Dense[i];
            if (!emitter.Visible || emitter.RuntimeId == 0)
                continue;

            if (!_particleRuntimes.TryGetValue(emitter.RuntimeId, out ParticleRuntime? runtime) || runtime.Handles.Count == 0)
                continue;

            for (int hIdx = 0; hIdx < runtime.Handles.Count; hIdx++)
            {
                int handle = runtime.Handles[hIdx];
                if (!_particleManager.Exists(handle))
                    continue;

                Vector3 handlePos = _particleManager.GetLocation(handle);
                float dist = Vector3.Distance(cameraPos, handlePos) + emitter.SortBias;
                int itemIndex = _particleTransparentItems.Count;
                _particleTransparentItems.Add(new ParticleTransparentItem { Handle = handle });
                sortQueue.Add(new TransparentSortEntry
                {
                    SortKey = dist * MathF.Abs(dist),
                    Order = sortQueue.Count,
                    ItemIndex = itemIndex,
                    IsParticle = true,
                });
            }
        }

        return _particleTransparentItems.Count > 0;
    }

    private static bool TryGetParticleCommandRange(int itemIndex, out int cmdStart, out int cmdCount)
    {
        if (_particleRenderer == null || (uint)itemIndex >= (uint)_particleTransparentItems.Count)
        {
            cmdStart = 0;
            cmdCount = 0;
            return false;
        }

        ParticleTransparentItem item = _particleTransparentItems[itemIndex];
        cmdStart = item.CmdStart;
        cmdCount = item.CmdCount;
        return cmdCount > 0;
    }

    private static void PrepareParticleFrame(in Frame frame, List<TransparentSortEntry> sortQueue)
    {
        if (_particleManager == null || _particleRenderer == null)
            return;

        Vector3 camPos = frame.Camera.CameraWorldMatrix.Translation;
        Vector3 camForward = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitZ, frame.Camera.CameraWorldMatrix));

        _particleRenderer.Time = _particleTotalTime;
        _particleRenderer.CameraMatrix = frame.Camera.ViewMatrix;
        _particleRenderer.ProjectionMatrix = frame.Camera.ProjectionMatrix;
        _particleRenderer.LightDirection = Vector3.Normalize(frame.CsmLightDir);
        _particleRenderer.LightColor = new Efk.Color(255, 255, 255, 255);
        _particleRenderer.LightAmbientColor = new Efk.Color(64, 64, 64, 255);
        _particleManager.SetLayerParameter(0, new Efk.LayerParameter { ViewerPosition = camPos });

        _particleRenderer.BeginParticleFrame();

        var drawParam = new Efk.DrawParameter
        {
            ViewProjectionMatrix = frame.Camera.ViewProjectionMatrix,
            RenderingCoordinateMatrix = Matrix4x4.Identity,
            ZNear = 0f,
            ZFar = 1f,
            CameraPosition = camPos,
            CameraFrontDirection = camForward,
            CameraCullingMask = -1,
        };

        for (int q = 0; q < sortQueue.Count; q++)
        {
            TransparentSortEntry entry = sortQueue[q];
            if (!entry.IsParticle)
                continue;

            ParticleTransparentItem item = _particleTransparentItems[entry.ItemIndex];
            int cmdStart = _particleRenderer.CommandCount;
            _particleRenderer.BeginRendering();
            _particleManager.DrawHandle(item.Handle, in drawParam);
            _particleRenderer.EndRendering();
            item.CmdStart = cmdStart;
            item.CmdCount = _particleRenderer.CommandCount - cmdStart;
            _particleTransparentItems[entry.ItemIndex] = item;
        }

        _particleRenderer.UploadSpriteVertices(frame.Command);
    }
}
