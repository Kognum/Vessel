using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

[StructLayout(LayoutKind.Sequential)]
internal struct ContactShadowUniforms
{
    public Matrix4x4 Proj;
    public Matrix4x4 ProjInv;
    public Matrix4x4 CamWorld;
    public Vector4 LightDirView;
    public float MaxDistance;
    public float Thickness;
    public float Bias;
    public uint Steps;
}

public static partial class GraphicsServer
{
    public static bool ContactShadowsEnabled = true;
    public static float ContactShadowDistance = 0.4f;
    public static float ContactShadowThickness = 0.1f;

    private const uint ContactShadowSteps = 16u;
    private const float ContactShadowBias = 1.0f;

    private static IntPtr _contactShadowPipeline;
    private static GpuTexture? _contactShadow;
    private static readonly SDL.GPUTextureSamplerBinding[] _contactShadowSamplers = new SDL.GPUTextureSamplerBinding[2];

    private static void InitializeContactShadows()
    {
        _contactShadowPipeline = CreateShaderPipeline(
            "fullscreen.vert", "contact_shadows.frag",
            [SDL.GPUTextureFormat.R8Unorm],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 2u, fragmentUniforms: 1u);
    }

    private static void ResizeContactShadowTargets(int width, int height)
    {
        if (_contactShadow?.Width == width && _contactShadow.Height == height)
            return;

        _contactShadow?.Dispose();
        _contactShadow = new GpuTexture(
            Context, width, height, SDL.GPUTextureFormat.R8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Nearest,
            addressMode: SDL.GPUSamplerAddressMode.ClampToEdge,
            label: "ContactShadow");
    }

    private static void CleanupContactShadows()
    {
        _contactShadow?.Dispose();
        _contactShadow = null;

        if (_contactShadowPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _contactShadowPipeline);
            _contactShadowPipeline = IntPtr.Zero;
        }
    }

    private static unsafe void ExecuteContactShadows(in Frame frame)
    {
        if (!ContactShadowsEnabled || !frame.CsmEnabled || _contactShadow == null || _depth == null || _normal == null)
            return;

        Vector3 lightDirView = Vector3.TransformNormal(frame.CsmLightDir, frame.Camera.ViewMatrix);
        lightDirView = lightDirView.LengthSquared() > 1e-8f ? Vector3.Normalize(lightDirView) : Vector3.UnitY;

        var output = ColorTarget(_contactShadow.Handle);
        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _contactShadowPipeline);

        var uniforms = new ContactShadowUniforms
        {
            Proj = frame.Camera.ProjectionMatrix,
            ProjInv = frame.Camera.ProjectionMatrixInverse,
            CamWorld = frame.Camera.CameraWorldMatrix,
            LightDirView = new Vector4(lightDirView, 0f),
            MaxDistance = MathF.Max(0.01f, ContactShadowDistance),
            Thickness = MathF.Max(0.001f, ContactShadowThickness),
            Bias = ContactShadowBias,
            Steps = ContactShadowSteps
        };
        PushFragment(frame.Command, uniforms);

        _contactShadowSamplers[0] = _depth.Binding;
        _contactShadowSamplers[1] = _normal.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _contactShadowSamplers, (uint)_contactShadowSamplers.Length);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);
    }
}
