using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

internal enum LightType
{
    Directional,
    Point,
    Spot
}

[StructLayout(LayoutKind.Sequential)]
internal struct GpuLight
{
    public Vector4 PositionRange;
    public Vector4 DirectionCosOuter;
    public Vector4 ColorIntensity;
    public uint Type;
    public float CosInner;
    public int ShadowIndex;
    public float ShadowBias;
}

[InlineArray(GraphicsServer.MaxLights)]
internal struct GpuLightArray
{
    private GpuLight _element0;
}

[InlineArray(GraphicsServer.MaxSpotShadows)]
internal struct SpotShadowMatrixArray
{
    private Matrix4x4 _element0;
}

[StructLayout(LayoutKind.Sequential)]
public struct GBufferUniforms
{
    public Matrix4x4 ViewProj, Model, NormalMat;
    public Vector4 BaseColor;
    public Vector4 EmissiveColor;
    public uint HasTexture;
    public float Roughness, Metalness, Specular;
    public uint HasNormalMap;
    public float NormalScale;
    public uint HasMetallicRoughnessMap;
    public uint HasEmissiveMap;
    public uint AlphaMode;
    public float AlphaCutoff;
    public Vector2 AlphaPadding;
}

[StructLayout(LayoutKind.Sequential)]
internal struct CompositeUniforms
{
    public Matrix4x4 ProjInv, CamWorld, Cascade0, Cascade1, Cascade2, Cascade3;
    public Vector4 Splits, CamPos;
    public uint CsmEnabled;
    public uint HasEnvironment;
    public float AmbientIntensity;
    public float SkyboxExposure;
    public Vector4 EnvironmentSh0, EnvironmentSh1, EnvironmentSh2, EnvironmentSh3, EnvironmentSh4,
        EnvironmentSh5, EnvironmentSh6, EnvironmentSh7, EnvironmentSh8;
    public uint LightCount;
    public Vector3 LightPadding;
    public Vector4 BackgroundColor;
    public Vector4 AmbientLightColor;
    public uint AmbientLightSource;
    public uint GiEnabled;
    public float GiIntensity;
    public uint ContactShadowsEnabled;
    public GpuLightArray Lights;
    public SpotShadowMatrixArray SpotShadowMatrices;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PresentUniforms
{
    public float Exposure;
    public uint TonemappingMode;
    public uint Padding;
    public float Gamma;
}

internal struct Frame
{
    public IntPtr Command;
    public IntPtr Swapchain;
    public int Width;
    public int Height;
    public CameraComponent Camera;
    public CompositeUniforms Lighting;
    public int SpotShadowCount;
    public uint GiLightCount;
    public bool CsmEnabled;
    public Vector3 CsmLightDir;
}

public static partial class GraphicsServer
{
    public static float Gamma = 1f;
    
    public static float RenderScale = 1f;

    internal const int MaxLights = 64;

    private static bool _encodeSrgb;
    private static IntPtr _gbufferPipeline, _doubleSidedPipeline, _compositePipeline, _presentPipeline;
    private static GpuTexture _white = null!;
    private static GpuTexture _flatNormal = null!;
    private static GpuTexture? _depth, _normal, _albedo, _emissive, _sceneHdr, _sceneLdr;
    private static CpuTexture? _cachedEnvironmentTexture;
    private static GpuTexture? _gpuEnvironmentTexture;
    private static GpuTexture? _gpuEnvironmentPrefiltered;
    private const int SpecularEnvBaseWidth = 512;
    private const int SpecularEnvBaseHeight = 256;
    private const int SpecularEnvMipCount = 6;
    private static readonly Vector4[] _environmentDiffuseSh = new Vector4[9];
    private static readonly MaterialData _defaultMaterial = new();

    private static void InitializeRenderer()
    {
        var swapchainFormat = SDL.GetGPUSwapchainTextureFormat(Context.Device, Context.Window);
        _encodeSrgb = swapchainFormat is not (SDL.GPUTextureFormat.R8G8B8A8UnormSRGB or SDL.GPUTextureFormat.B8G8R8A8UnormSRGB);

        _gbufferPipeline = CreateShaderPipeline(
            "gbuffer.vert", "gbuffer.frag",
            [SDL.GPUTextureFormat.R16G16B16A16Float, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureFormat.R16G16B16A16Float],
            true, cull: true, fragmentSamplers: 4u);
        _doubleSidedPipeline = CreateShaderPipeline(
            "gbuffer.vert", "gbuffer.frag",
            [SDL.GPUTextureFormat.R16G16B16A16Float, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureFormat.R16G16B16A16Float],
            true, fragmentSamplers: 4u);
        _compositePipeline = CreateShaderPipeline(
            "fullscreen.vert", "composite.frag",
            [SDL.GPUTextureFormat.R16G16B16A16Float],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 11u, fragmentUniforms: 1u);
        _presentPipeline = CreateShaderPipeline(
            "fullscreen.vert", "present.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 1u, fragmentUniforms: 1u);

        InitializeShadows();
        InitializeSkinning();
        InitializeContactShadows();
        InitializeGi();
        InitializeParticles();
        InitializeTransparent();
        InitializeAntiAliasing(swapchainFormat);
        InitializeUpscaling(swapchainFormat);
        InitializeColorCorrection();

        _white = new GpuTexture(Context, 1, 1, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureUsageFlags.Sampler);
        _white.UploadLayer<byte>([255, 255, 255, 255], 4);
        _flatNormal = new GpuTexture(Context, 1, 1, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureUsageFlags.Sampler);
        _flatNormal.UploadLayer<byte>([128, 128, 255, 255], 4);
    }

    private static void CleanupRenderer()
    {
        SDL.WaitForGPUIdle(Context.Device);

        var meshPool = Game.CurrentWorld.GetPool<MeshComponent>();
        for (int i = 0; i < meshPool.Count; i++)
        {
            DisposeMeshResources(ref meshPool.Dense[i]);
        }

        _depth?.Dispose();
        _depth = null;
        _normal?.Dispose();
        _normal = null;
        _albedo?.Dispose();
        _albedo = null;
        _emissive?.Dispose();
        _emissive = null;
        _sceneHdr?.Dispose();
        _sceneHdr = null;
        _sceneLdr?.Dispose();
        _sceneLdr = null;

        _gpuEnvironmentTexture?.Dispose();
        _gpuEnvironmentTexture = null;
        _gpuEnvironmentPrefiltered?.Dispose();
        _gpuEnvironmentPrefiltered = null;
        _cachedEnvironmentTexture = null;
        Array.Clear(_environmentDiffuseSh);

        _white?.Dispose();
        _white = null!;
        _flatNormal?.Dispose();
        _flatNormal = null!;

        ClearMeshBounds();
        CleanupShadows();
        CleanupSkinning();
        CleanupContactShadows();
        CleanupGi();
        CleanupParticles();
        CleanupTransparent();
        CleanupAntiAliasing();
        CleanupUpscaling();
        CleanupColorCorrection();

        if (_gbufferPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _gbufferPipeline);
            _gbufferPipeline = IntPtr.Zero;
        }
        if (_doubleSidedPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _doubleSidedPipeline);
            _doubleSidedPipeline = IntPtr.Zero;
        }
        if (_compositePipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _compositePipeline);
            _compositePipeline = IntPtr.Zero;
        }
        if (_presentPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _presentPipeline);
            _presentPipeline = IntPtr.Zero;
        }
    }

    private static void PrepareSceneResources()
    {
        PrepareEnvironment();
        PrepareColorCorrectionLut();

        var pool = Game.CurrentWorld.GetPool<MeshComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            ref var instance = ref pool.Dense[i];

            if (instance.GpuBuffers == null && instance.Mesh.Vertices.Length > 0 && instance.Mesh.Indices.Length > 0)
                instance.GpuBuffers = new GpuMesh(Context, instance.Mesh);

            for (int m = 0; m < instance.Materials.Length; m++)
            {
                ref var material = ref instance.Materials[m];
                if (material.GpuDiffuseTexture == null && material.DiffuseMap?.Rgba8Data != null)
                    material.GpuDiffuseTexture = UploadMaterialTexture(material.DiffuseMap, SDL.GPUTextureFormat.R8G8B8A8UnormSRGB);
                if (material.GpuNormalTexture == null && material.NormalMap?.Rgba8Data != null)
                    material.GpuNormalTexture = UploadMaterialTexture(material.NormalMap, SDL.GPUTextureFormat.R8G8B8A8Unorm);
                if (material.GpuMetallicRoughnessTexture == null && material.MetallicRoughnessMap?.Rgba8Data != null)
                    material.GpuMetallicRoughnessTexture = UploadMaterialTexture(material.MetallicRoughnessMap, SDL.GPUTextureFormat.R8G8B8A8Unorm);
                if (material.GpuEmissiveTexture == null && material.EmissiveMap?.Rgba8Data != null)
                    material.GpuEmissiveTexture = UploadMaterialTexture(material.EmissiveMap, SDL.GPUTextureFormat.R8G8B8A8UnormSRGB);
            }
        }
    }

    public static SDL.GPUFilter TextureFiltering = SDL.GPUFilter.Linear;
    private static GpuTexture UploadMaterialTexture(CpuTexture data, SDL.GPUTextureFormat format)
    {
        var texture = new GpuTexture(
            Context, data.Width, data.Height, format,
            SDL.GPUTextureUsageFlags.Sampler, filter: TextureFiltering,
            addressMode: SDL.GPUSamplerAddressMode.Repeat);
        try
        {
            texture.UploadLayer(data.Rgba8Data!, 4);
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    private static void ResizeRenderTargets(int width, int height)
    {
        if (_depth?.Width == width && _depth.Height == height)
            return;

        _depth?.Dispose();
        _normal?.Dispose();
        _albedo?.Dispose();
        _emissive?.Dispose();
        _sceneHdr?.Dispose();
        DisposeDistortionBackground();
        _sceneLdr?.Dispose();

        _depth = new(Context, width, height, SDL.GPUTextureFormat.D32Float, SDL.GPUTextureUsageFlags.DepthStencilTarget | SDL.GPUTextureUsageFlags.Sampler);
        _normal = new(Context, width, height, SDL.GPUTextureFormat.R16G16B16A16Float, SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler);
        _albedo = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler);
        _emissive = new(Context, width, height, SDL.GPUTextureFormat.R16G16B16A16Float, SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler);
        _sceneHdr = new(Context, width, height, SDL.GPUTextureFormat.R16G16B16A16Float, SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler, filter: SDL.GPUFilter.Linear);
        _sceneLdr = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm, SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler, filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
    }

    public static void Draw()
    {
        PrepareSceneResources();

        var command = Assert.SdlPointer(SDL.AcquireGPUCommandBuffer(Context.Device));
        if (!SDL.WaitAndAcquireGPUSwapchainTexture(command, Context.Window, out var swapchain, out uint width, out uint height))
        {
            SDL.CancelGPUCommandBuffer(command);
            throw new InvalidOperationException(SDL.GetError());
        }

        if (swapchain == IntPtr.Zero || width == 0 || height == 0)
        {
            Assert.SdlCondition(SDL.SubmitGPUCommandBuffer(command));
            return;
        }

        UpdateWorldMatrices();
        float renderScale = Math.Clamp(RenderScale, 0.1f, 2f);
        int renderWidth = Math.Max(1, (int)MathF.Round(width * renderScale));
        int renderHeight = Math.Max(1, (int)MathF.Round(height * renderScale));
        ResizeRenderTargets(renderWidth, renderHeight);
        ResizeGiTargets(renderWidth, renderHeight);
        ResizeContactShadowTargets(renderWidth, renderHeight);
        ResizeAntiAliasingTargets(Math.Min(renderWidth, (int)width), Math.Min(renderHeight, (int)height));
        ResizeUpscalingTargets((int)width, (int)height);
        ResizeColorCorrectionTargets(renderWidth, renderHeight);

        ref var camera = ref GetCurrentCamera(out Entity cameraEntity);
        camera.Aspect = (float)width / height;
        Matrix4x4 cameraWorld = cameraEntity != 0
            ? ComputeEntityWorldMatrix(Game.CurrentWorld, cameraEntity)
            : Matrix4x4.Identity;
        UpdateCameraMatrices(ref camera, in cameraWorld);

        var frame = new Frame
        {
            Command = command,
            Swapchain = swapchain,
            Width = (int)width,
            Height = (int)height,
            Camera = camera
        };
        frame.SpotShadowCount = PopulateLights(
            ref frame.Lighting.Lights,
            ref frame.Lighting.SpotShadowMatrices,
            out uint lightCount,
            out frame.CsmEnabled,
            out frame.CsmLightDir
        );
        frame.Lighting.LightCount = lightCount;
        frame.Lighting.CsmEnabled = frame.CsmEnabled ? 1u : 0u;
        AppendParticleLights(ref frame.Lighting.Lights, ref frame.Lighting.LightCount, out frame.GiLightCount);

        ExecuteSkinning(in frame);
        ExecuteDirectionalShadows(in frame);
        ExecuteSpotShadows(in frame);
        
        DrawGBuffer(in frame);
        ExecuteGi(in frame);
        ExecuteContactShadows(in frame);
        DrawLighting(ref frame);
        DrawTransparent(in frame);
        DrawPresent(in frame);
        
        DrawColorCorrection(in frame);
        DrawAntiAliasing(in frame);
        DrawUpscale(in frame);

        UiServer.Render(frame.Command, frame.Swapchain, frame.Width, frame.Height);
        
#if DEBUG
        InspectorServer.Render(frame.Command, frame.Swapchain, frame.Width, frame.Height);
#endif

        Assert.SdlCondition(SDL.SubmitGPUCommandBuffer(frame.Command));
        FlushParticlePendingReleases();
        UiServer.PostRender();
    }

    private static unsafe void DrawGBuffer(in Frame frame)
    {
        SDL.GPUColorTargetInfo* targets = stackalloc SDL.GPUColorTargetInfo[3];
        targets[0] = ColorTarget(_normal!.Handle);
        targets[1] = ColorTarget(_albedo!.Handle);
        targets[2] = ColorTarget(_emissive!.Handle);

        var depth = new SDL.GPUDepthStencilTargetInfo
        {
            Texture = _depth!.Handle,
            ClearDepth = 1,
            LoadOp = SDL.GPULoadOp.Clear,
            StoreOp = SDL.GPUStoreOp.Store,
            StencilLoadOp = SDL.GPULoadOp.DontCare,
            StencilStoreOp = SDL.GPUStoreOp.DontCare
        };

        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)targets, 3, in depth));
        var pool = Game.CurrentWorld.GetPool<MeshComponent>();

        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly var instance = ref pool.Dense[i];
            if (!instance.Visible || instance.GpuBuffers == null)
                continue;

            if (instance.Mesh.Groups.Count == 0)
            {
                var material = instance.Materials.Length > 0 ? instance.Materials[0] : _defaultMaterial;
                if (material.AlphaMode == AlphaMode.Blend)
                    continue;

                BindMesh(pass, instance.GpuBuffers);
                Matrix4x4.Invert(instance.WorldMatrix, out var inverse);
                Matrix4x4 normalMat = Matrix4x4.Transpose(inverse);
                DrawSubmesh(pass, frame.Command, in frame.Camera, instance.WorldMatrix, normalMat, in material, instance.GpuBuffers.IndexCount, 0);
            }
            else
            {
                bool bound = false;
                Matrix4x4 normalMat = Matrix4x4.Identity;

                foreach (var group in instance.Mesh.Groups)
                {
                    var material = (uint)group.MaterialIndex < (uint)instance.Materials.Length
                        ? instance.Materials[group.MaterialIndex]
                        : _defaultMaterial;
                    if (material.AlphaMode == AlphaMode.Blend)
                        continue;

                    if (!bound)
                    {
                        BindMesh(pass, instance.GpuBuffers);
                        Matrix4x4.Invert(instance.WorldMatrix, out var inverse);
                        normalMat = Matrix4x4.Transpose(inverse);
                        bound = true;
                    }

                    DrawSubmesh(pass, frame.Command, in frame.Camera, instance.WorldMatrix, normalMat, in material, group.IndexCount, group.StartIndex);
                }
            }
        }

        SDL.EndGPURenderPass(pass);
    }

    private static GBufferUniforms BuildMaterialUniforms(
        in CameraComponent camera,
        in Matrix4x4 worldMatrix,
        in Matrix4x4 normalMat,
        in MaterialData material) => new()
    {
        ViewProj = camera.ViewProjectionMatrix,
        Model = worldMatrix,
        NormalMat = normalMat,
        BaseColor = new Vector4(material.BaseColorLinear, material.Opacity),
        EmissiveColor = new Vector4(material.EmissiveColorLinear, 1f),
        HasTexture = material.GpuDiffuseTexture != null ? 1u : 0u,
        Roughness = material.Roughness,
        Metalness = material.Metallic,
        Specular = material.Specular,
        HasNormalMap = material.GpuNormalTexture != null ? 1u : 0u,
        NormalScale = material.NormalScale,
        HasMetallicRoughnessMap = material.GpuMetallicRoughnessTexture != null ? 1u : 0u,
        HasEmissiveMap = material.GpuEmissiveTexture != null ? 1u : 0u,
        AlphaMode = (uint)material.AlphaMode,
        AlphaCutoff = material.AlphaCutoff
    };

    private static void DrawSubmesh(
        IntPtr pass,
        IntPtr command,
        in CameraComponent camera,
        Matrix4x4 worldMatrix,
        Matrix4x4 normalMat,
        in MaterialData material,
        int indexCount,
        int startIndex)
    {
        SDL.BindGPUGraphicsPipeline(pass, material.DoubleSided ? _doubleSidedPipeline : _gbufferPipeline);
        var uniforms = BuildMaterialUniforms(in camera, in worldMatrix, in normalMat, in material);
        PushVertex(command, uniforms);
        PushFragment(command, uniforms);
        _gbufferSamplers[0] = (material.GpuDiffuseTexture ?? _white).Binding;
        _gbufferSamplers[1] = (material.GpuNormalTexture ?? _flatNormal).Binding;
        _gbufferSamplers[2] = (material.GpuMetallicRoughnessTexture ?? _white).Binding;
        _gbufferSamplers[3] = (material.GpuEmissiveTexture ?? _white).Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _gbufferSamplers, (uint)_gbufferSamplers.Length);
        SDL.DrawGPUIndexedPrimitives(pass, (uint)indexCount, 1, (uint)startIndex, 0, 0);
    }

    private static unsafe void DrawLighting(ref Frame frame)
    {
        var output = ColorTarget(_sceneHdr!.Handle);
        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _compositePipeline);

        var env = Game.CurrentWorld.Environment;
        ref var uniforms = ref frame.Lighting;

        uniforms.ProjInv = frame.Camera.ProjectionMatrixInverse;
        uniforms.CamWorld = frame.Camera.CameraWorldMatrix;
        uniforms.Cascade0 = _cascadeViewProj[0];
        uniforms.Cascade1 = _cascadeViewProj[1];
        uniforms.Cascade2 = _cascadeViewProj[2];
        uniforms.Cascade3 = _cascadeViewProj[3];
        uniforms.Splits = _cascadeSplits;
        uniforms.CamPos = new Vector4(frame.Camera.CameraWorldMatrix.Translation, 1f);
        uniforms.HasEnvironment = _gpuEnvironmentTexture != null ? 1u : 0u;
        uniforms.AmbientIntensity = 1f;
        uniforms.EnvironmentSh0 = _environmentDiffuseSh[0];
        uniforms.EnvironmentSh1 = _environmentDiffuseSh[1];
        uniforms.EnvironmentSh2 = _environmentDiffuseSh[2];
        uniforms.EnvironmentSh3 = _environmentDiffuseSh[3];
        uniforms.EnvironmentSh4 = _environmentDiffuseSh[4];
        uniforms.EnvironmentSh5 = _environmentDiffuseSh[5];
        uniforms.EnvironmentSh6 = _environmentDiffuseSh[6];
        uniforms.EnvironmentSh7 = _environmentDiffuseSh[7];
        uniforms.EnvironmentSh8 = _environmentDiffuseSh[8];
        uniforms.SkyboxExposure = MathF.Max(0f, env.TonemappingExposure);
        uniforms.BackgroundColor = new Vector4(env.BackgroundColor, 1f);
        uniforms.AmbientLightColor = new Vector4(env.AmbientLightColor, 1f);
        uniforms.AmbientLightSource = (uint)env.AmbientLightSource;
        uniforms.GiEnabled = (GiEnabled && _giOutput != null) ? 1u : 0u;
        uniforms.GiIntensity = MathF.Max(0f, GiIntensity);
        uniforms.ContactShadowsEnabled = (ContactShadowsEnabled && frame.CsmEnabled && _contactShadow != null) ? 1u : 0u;

        PushFragment(frame.Command, uniforms);

        _compositeSamplers[0] = _depth!.Binding;
        _compositeSamplers[1] = _normal!.Binding;
        _compositeSamplers[2] = _albedo!.Binding;
        _compositeSamplers[3] = _directionalShadowMapArray.Binding;
        _compositeSamplers[4] = (_gpuEnvironmentTexture ?? _white).Binding;
        _compositeSamplers[5] = _spotShadowMapArray.Binding;
        _compositeSamplers[6] = _emissive!.Binding;
        _compositeSamplers[7] = (_gpuEnvironmentPrefiltered ?? _white).Binding;
        _compositeSamplers[8] = (_giOutput ?? _white).Binding;
        _compositeSamplers[9] = (_giSkyVis ?? _white).Binding;
        _compositeSamplers[10] = (_contactShadow ?? _white).Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _compositeSamplers, (uint)_compositeSamplers.Length);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);
    }

    private static unsafe void DrawPresent(in Frame frame)
    {
        var output = ColorTarget(_sceneLdr!.Handle);
        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _presentPipeline);

        var env = Game.CurrentWorld.Environment;
        var uniforms = new PresentUniforms
        {
            Exposure = MathF.Max(0f, env.TonemappingExposure),
            TonemappingMode = (uint)env.Tonemapping,
            Gamma = MathF.Max(1e-4f, Gamma)
        };
        PushFragment(frame.Command, uniforms);

        _singleSamplerBinding[0] = _sceneHdr!.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);
    }

    private static int PopulateLights(
        ref GpuLightArray lights,
        ref SpotShadowMatrixArray spotShadowMatrices,
        out uint lightCount,
        out bool csmEnabled,
        out Vector3 csmLightDir)
    {
        var world = Game.CurrentWorld;
        int count = 0;
        int spotShadowCount = 0;
        bool hasCsmLight = false;
        csmEnabled = false;
        csmLightDir = Vector3.UnitY;

        var directionalPool = world.GetPool<DirectionalLightComponent>();
        for (int i = 0; i < directionalPool.Count && count < MaxLights; i++)
        {
            ref readonly var light = ref directionalPool.Dense[i];
            Entity entity = directionalPool.DenseToEntity[i];
            Matrix4x4 worldMatrix = ComputeEntityWorldMatrix(world, entity);
            ExtractWorldPose(in worldMatrix, out Vector3 worldPos, out Vector3 forward, out _);

            Vector3 dirToSource = -forward;
            int shadowIndex = -1;

            if (!hasCsmLight && light.CastShadow)
            {
                hasCsmLight = true;
                csmEnabled = true;
                csmLightDir = dirToSource;
                shadowIndex = 0;
            }

            lights[count++] = new GpuLight
            {
                PositionRange = new Vector4(worldPos, 0f),
                DirectionCosOuter = new Vector4(dirToSource, 0f),
                ColorIntensity = new Vector4(light.Color * light.Intensity, 1f),
                Type = (uint)LightType.Directional,
                CosInner = 0f,
                ShadowIndex = shadowIndex,
                ShadowBias = light.ShadowBias
            };
        }

        var spotPool = world.GetPool<SpotLightComponent>();
        for (int i = 0; i < spotPool.Count && count < MaxLights; i++)
        {
            ref readonly var light = ref spotPool.Dense[i];
            Entity entity = spotPool.DenseToEntity[i];
            Matrix4x4 worldMatrix = ComputeEntityWorldMatrix(world, entity);
            ExtractWorldPose(in worldMatrix, out Vector3 worldPos, out Vector3 forward, out _);

            float halfAngleRad = Math.Clamp(light.Angle, 0.1f, 179f) * 0.5f * (MathF.PI / 180f);
            Vector4 directionCosOuter = new(forward, MathF.Cos(halfAngleRad));
            float cosInner = MathF.Cos(halfAngleRad * 0.8f);
            int shadowIndex = -1;

            if (light.CastShadow && spotShadowCount < MaxSpotShadows)
            {
                shadowIndex = spotShadowCount;
                Vector3 up = MathF.Abs(forward.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
                Matrix4x4 view = Matrix4x4.CreateLookAt(worldPos, worldPos + forward, up);
                Matrix4x4 proj = CreatePerspectiveZeroToOne(halfAngleRad * 2f, 1.0f, 0.1f, MathF.Max(0.2f, light.Range));
                Matrix4x4 viewProj = view * proj;
                _spotShadowMatrices[spotShadowCount] = viewProj;
                spotShadowMatrices[spotShadowCount] = viewProj;
                spotShadowCount++;
            }

            lights[count++] = new GpuLight
            {
                PositionRange = new Vector4(worldPos, light.Range),
                DirectionCosOuter = directionCosOuter,
                ColorIntensity = new Vector4(light.Color * light.Intensity, light.Attenuation),
                Type = (uint)LightType.Spot,
                CosInner = cosInner,
                ShadowIndex = shadowIndex,
                ShadowBias = light.ShadowBias
            };
        }

        var pointPool = world.GetPool<PointLightComponent>();
        for (int i = 0; i < pointPool.Count && count < MaxLights; i++)
        {
            ref readonly var light = ref pointPool.Dense[i];
            Entity entity = pointPool.DenseToEntity[i];
            Matrix4x4 worldMatrix = ComputeEntityWorldMatrix(world, entity);
            ExtractWorldPose(in worldMatrix, out Vector3 worldPos, out _, out _);

            lights[count++] = new GpuLight
            {
                PositionRange = new Vector4(worldPos, light.Range),
                DirectionCosOuter = Vector4.Zero,
                ColorIntensity = new Vector4(light.Color * light.Intensity, light.Attenuation),
                Type = (uint)LightType.Point,
                CosInner = 0f,
                ShadowIndex = -1,
                ShadowBias = 0f
            };
        }

        lightCount = (uint)count;
        return spotShadowCount;
    }

    private static void PrepareEnvironment()
    {
        var env = Game.CurrentWorld.Environment;
        var cpuTexture = env.BackgroundTexture;
        if (ReferenceEquals(cpuTexture, _cachedEnvironmentTexture))
            return;

        _gpuEnvironmentTexture?.Dispose();
        _gpuEnvironmentTexture = null;
        _gpuEnvironmentPrefiltered?.Dispose();
        _gpuEnvironmentPrefiltered = null;
        _cachedEnvironmentTexture = cpuTexture;

        if (cpuTexture == null)
        {
            Array.Clear(_environmentDiffuseSh);
            return;
        }

        int width = cpuTexture.Width, height = cpuTexture.Height;
        var pixels = cpuTexture.Rgba32FloatData;
        if (width <= 0 || height <= 0 || pixels == null || pixels.Length != checked(width * height * 4))
            throw new ArgumentException("Expected an HDR environment with RGBA float pixels.", nameof(env.BackgroundTexture));

        var gpuTexture = new GpuTexture(
            Context, width, height, SDL.GPUTextureFormat.R32G32B32A32Float,
            SDL.GPUTextureUsageFlags.Sampler, filter: TextureFiltering,
            addressMode: SDL.GPUSamplerAddressMode.Repeat);
        try
        {
            gpuTexture.UploadLayer(pixels, sizeof(float) * 4);
            _gpuEnvironmentTexture = gpuTexture;
        }
        catch
        {
            gpuTexture.Dispose();
            throw;
        }

        _gpuEnvironmentPrefiltered = CreatePrefilteredEnvironmentTexture(width, height, pixels);
        ComputeEnvironmentDiffuseSh(cpuTexture, pixels, _environmentDiffuseSh);
    }

    private static GpuTexture CreatePrefilteredEnvironmentTexture(int srcWidth, int srcHeight, float[] srcPixels)
    {
        var prefiltered = new GpuTexture(
            Context, SpecularEnvBaseWidth, SpecularEnvBaseHeight,
            SDL.GPUTextureFormat.R32G32B32A32Float, SDL.GPUTextureUsageFlags.Sampler,
            mipLevelCount: SpecularEnvMipCount,
            filter: SDL.GPUFilter.Linear,
            addressMode: SDL.GPUSamplerAddressMode.Repeat);
        try
        {
            for (int mip = 0; mip < SpecularEnvMipCount; mip++)
            {
                int mipW = Math.Max(1, SpecularEnvBaseWidth >> mip);
                int mipH = Math.Max(1, SpecularEnvBaseHeight >> mip);
                float roughness = mip / (float)(SpecularEnvMipCount - 1);
                var mipData = new float[mipW * mipH * 4];

                if (mip == 0)
                {
                    Parallel.For(0, mipH, y =>
                    {
                        float v = (y + 0.5f) / mipH;
                        for (int x = 0; x < mipW; x++)
                        {
                            float u = (x + 0.5f) / mipW;
                            Vector3 color = ClampHdrLuminance(SampleEquirectangularBilinear(srcPixels, srcWidth, srcHeight, u, v), 10f);
                            int dst = (y * mipW + x) * 4;
                            mipData[dst] = color.X;
                            mipData[dst + 1] = color.Y;
                            mipData[dst + 2] = color.Z;
                            mipData[dst + 3] = 1f;
                        }
                    });
                }
                else
                {
                    const int sampleCount = 64;
                    float alpha = MathF.Max(0.001f, roughness * roughness);
                    float alpha2 = alpha * alpha;

                    Parallel.For(0, mipH, y =>
                    {
                        float theta = MathF.PI * (y + 0.5f) / mipH;
                        float sinTheta = MathF.Sin(theta);
                        float cosTheta = MathF.Cos(theta);

                        for (int x = 0; x < mipW; x++)
                        {
                            float phi = 2f * MathF.PI * ((x + 0.5f) / mipW - 0.5f);
                            Vector3 N = new(sinTheta * MathF.Cos(phi), cosTheta, sinTheta * MathF.Sin(phi));
                            Vector3 up = MathF.Abs(N.Y) < 0.999f ? Vector3.UnitY : Vector3.UnitX;
                            Vector3 tangent = Vector3.Normalize(Vector3.Cross(up, N));
                            Vector3 bitangent = Vector3.Cross(N, tangent);

                            Vector3 sum = Vector3.Zero;
                            float totalWeight = 0f;

                            for (int i = 0; i < sampleCount; i++)
                            {
                                Vector2 xi = Hammersley(i, sampleCount);
                                float hPhi = 2f * MathF.PI * xi.X;
                                float hCosTheta = MathF.Sqrt((1f - xi.Y) / (1f + (alpha2 - 1f) * xi.Y));
                                float hSinTheta = MathF.Sqrt(MathF.Max(0f, 1f - hCosTheta * hCosTheta));

                                Vector3 H = tangent * (hSinTheta * MathF.Cos(hPhi))
                                    + bitangent * (hSinTheta * MathF.Sin(hPhi))
                                    + N * hCosTheta;
                                Vector3 L = 2f * Vector3.Dot(N, H) * H - N;
                                float nDotL = Vector3.Dot(N, L);
                                if (nDotL <= 0f)
                                    continue;

                                float u = MathF.Atan2(L.Z, L.X) / (2f * MathF.PI) + 0.5f;
                                float v = MathF.Acos(Math.Clamp(L.Y, -1f, 1f)) / MathF.PI;
                                sum += ClampHdrLuminance(SampleEquirectangularBilinear(srcPixels, srcWidth, srcHeight, u, v), 10f) * nDotL;
                                totalWeight += nDotL;
                            }

                            Vector3 result = totalWeight > 0f ? sum / totalWeight : Vector3.Zero;
                            int dst = (y * mipW + x) * 4;
                            mipData[dst] = result.X;
                            mipData[dst + 1] = result.Y;
                            mipData[dst + 2] = result.Z;
                            mipData[dst + 3] = 1f;
                        }
                    });
                }

                prefiltered.UploadLayer(mipData, sizeof(float) * 4, layer: 0, mip: (uint)mip, width: mipW, height: mipH);
            }

            return prefiltered;
        }
        catch
        {
            prefiltered.Dispose();
            throw;
        }
    }

    private static Vector3 ClampHdrLuminance(Vector3 color, float maxLuminance)
    {
        float lum = Vector3.Dot(color, new Vector3(0.2126f, 0.7152f, 0.0722f));
        return lum > maxLuminance ? color * (maxLuminance / lum) : color;
    }

    private static Vector2 Hammersley(int i, int count)
    {
        uint bits = (uint)i;
        bits = (bits << 16) | (bits >> 16);
        bits = ((bits & 0x55555555u) << 1) | ((bits & 0xAAAAAAAAu) >> 1);
        bits = ((bits & 0x33333333u) << 2) | ((bits & 0xCCCCCCCCu) >> 2);
        bits = ((bits & 0x0F0F0F0Fu) << 4) | ((bits & 0xF0F0F0F0u) >> 4);
        bits = ((bits & 0x00FF00FFu) << 8) | ((bits & 0xFF00FF00u) >> 8);
        return new Vector2(i / (float)count, bits * 2.3283064365386963e-10f);
    }

    private static Vector3 SampleEquirectangularBilinear(float[] pixels, int width, int height, float u, float v)
    {
        u -= MathF.Floor(u);
        float fx = u * width - 0.5f;
        float fy = Math.Clamp(v, 0f, 1f) * height - 0.5f;

        int x0 = ((int)MathF.Floor(fx) % width + width) % width;
        int x1 = (x0 + 1) % width;
        int y0 = Math.Clamp((int)MathF.Floor(fy), 0, height - 1);
        int y1 = Math.Clamp(y0 + 1, 0, height - 1);

        float tx = fx - MathF.Floor(fx);
        float ty = fy - MathF.Floor(fy);

        int i00 = (y0 * width + x0) * 4;
        int i10 = (y0 * width + x1) * 4;
        int i01 = (y1 * width + x0) * 4;
        int i11 = (y1 * width + x1) * 4;

        Vector3 c00 = new(pixels[i00], pixels[i00 + 1], pixels[i00 + 2]);
        Vector3 c10 = new(pixels[i10], pixels[i10 + 1], pixels[i10 + 2]);
        Vector3 c01 = new(pixels[i01], pixels[i01 + 1], pixels[i01 + 2]);
        Vector3 c11 = new(pixels[i11], pixels[i11 + 1], pixels[i11 + 2]);

        Vector3 top = Vector3.Lerp(c00, c10, tx);
        Vector3 bottom = Vector3.Lerp(c01, c11, tx);
        return Vector3.Lerp(top, bottom, ty);
    }

    private static void ComputeEnvironmentDiffuseSh(CpuTexture texture, float[] pixels, Vector4[] destination)
    {
        int width = texture.Width, height = texture.Height;
        var sums = new double[9, 3];
        Span<double> basis = stackalloc double[9];

        for (int y = 0; y < height; y++)
        {
            double theta = Math.PI * (y + 0.5) / height;
            double dy = Math.Cos(theta), radius = Math.Sin(theta);
            if (texture.FlipY) dy = -dy;
            double weight = 2 * Math.PI / width *
                (Math.Cos(Math.PI * y / height) - Math.Cos(Math.PI * (y + 1) / height));

            for (int x = 0; x < width; x++)
            {
                double phi = 2 * Math.PI * ((x + 0.5) / width - 0.5);
                double dx = radius * Math.Cos(phi), dz = radius * Math.Sin(phi);
                basis[0] = 0.2820947918;
                basis[1] = 0.4886025119 * dy;
                basis[2] = 0.4886025119 * dz;
                basis[3] = 0.4886025119 * dx;
                basis[4] = 1.0925484306 * dx * dy;
                basis[5] = 1.0925484306 * dy * dz;
                basis[6] = 0.3153915653 * (3 * dz * dz - 1);
                basis[7] = 1.0925484306 * dx * dz;
                basis[8] = 0.5462742153 * (dx * dx - dy * dy);

                int pixel = (y * width + x) * 4;
                for (int i = 0; i < 9; i++)
                    for (int c = 0; c < 3; c++)
                        sums[i, c] += pixels[pixel + c] * basis[i] * weight;
            }
        }

        for (int i = 0; i < 9; i++)
        {
            double convolution = i == 0 ? 1 : i < 4 ? 2.0 / 3 : 0.25;
            destination[i] = new(
                (float)(sums[i, 0] * convolution),
                (float)(sums[i, 1] * convolution),
                (float)(sums[i, 2] * convolution),
                0f);
        }
    }

    private static SDL.GPUColorTargetInfo ColorTarget(IntPtr texture, SDL.GPULoadOp loadOp = SDL.GPULoadOp.Clear) => new()
    {
        Texture = texture,
        ClearColor = new SDL.FColor { A = 1f },
        LoadOp = loadOp,
        StoreOp = SDL.GPUStoreOp.Store
    };
}
