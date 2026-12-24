// Mostly copy & pasted from: https://github.com/ocornut/imgui/blob/master/examples/example_sdl3_sdlgpu3/main.cpp

#if DEBUG

using System.Numerics;
using ImGuiNET;
using SDL3;
using Vessel.Servers;
using Vessel.Servers.Graphics;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static GraphicsContext? _ctx;
    private static IntPtr _imguiContext;
    private static IntPtr _pipeline;
    private static GpuTexture? _fontTexture;

    private static IntPtr _vertexBuffer;
    private static IntPtr _vertexTransferBuffer;
    private static uint _vertexBufferSize;

    private static IntPtr _indexBuffer;
    private static IntPtr _indexTransferBuffer;
    private static uint _indexBufferSize;

    public static bool IsVisible = true;
    public static SDL.Keycode ToggleKey = SDL.Keycode.Apostrophe; 

    internal static void Initialize(GraphicsContext ctx)
    {
        _ctx = ctx;

        _imguiContext = ImGui.CreateContext();
        ImGui.SetCurrentContext(_imguiContext);

        var io = ImGui.GetIO();
        io.NativePtr->IniFilename = null; // maybe change this l8r???? found it kinda annoying
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

        ImGui.StyleColorsDark();
        var style = ImGui.GetStyle();
        style.FrameRounding = 3.0f;
        style.GrabRounding = 3.0f;

        float mainScale = SDL.GetDisplayContentScale(SDL.GetPrimaryDisplay());
        if (mainScale > 0.0f) style.ScaleAllSizes(mainScale);

        CreateDeviceObjects();
    }
    internal static void Cleanup()
    {
        if (_ctx != null)
        {
            SDL.WaitForGPUIdle(_ctx.Device);

            ReleaseBuffer(ref _vertexBuffer);
            ReleaseBuffer(ref _indexBuffer);
            ReleaseTransferBuffer(ref _vertexTransferBuffer);
            ReleaseTransferBuffer(ref _indexTransferBuffer);
            _vertexBufferSize = 0;
            _indexBufferSize = 0;

            _fontTexture?.Dispose();
            _fontTexture = null;

            if (_pipeline != IntPtr.Zero)
            {
                SDL.ReleaseGPUGraphicsPipeline(_ctx.Device, _pipeline);
                _pipeline = IntPtr.Zero;
            }

            _ctx = null;
        }

        if (_imguiContext != IntPtr.Zero)
        {
            ImGui.DestroyContext(_imguiContext);
            _imguiContext = IntPtr.Zero;
        }

        IsVisible = false;
    }

    private static void CreateDeviceObjects()
    {
        var io = ImGui.GetIO();
        io.Fonts.GetTexDataAsRGBA32(out byte* pixels, out int width, out int height, out int bytesPerPixel);

        var byteSpan = new ReadOnlySpan<byte>(pixels, width * height * bytesPerPixel);
        _fontTexture = new GpuTexture(
            _ctx!,
            width,
            height,
            SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear,
            addressMode: SDL.GPUSamplerAddressMode.ClampToEdge
        );
        _fontTexture.UploadLayer(byteSpan.ToArray(), bytesPerPixel);
        io.Fonts.SetTexID(_fontTexture.Handle);

        var vertexShader = GraphicsServer.LoadShader("imgui.vert", SDL.GPUShaderStage.Vertex, 0, 1);
        var fragmentShader = GraphicsServer.LoadShader("imgui.frag", SDL.GPUShaderStage.Fragment, 1, 0);
        try
        {
            var vertexBufferDesc = new SDL.GPUVertexBufferDescription
            {
                Slot = 0,
                Pitch = (uint)sizeof(ImDrawVert),
                InputRate = SDL.GPUVertexInputRate.Vertex
            };

            SDL.GPUVertexAttribute* attributes = stackalloc SDL.GPUVertexAttribute[3];
            attributes[0] = new()
            {
                Location = 0,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float2,
                Offset = 0
            };
            attributes[1] = new()
            {
                Location = 1,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float2,
                Offset = 8
            };
            attributes[2] = new()
            {
                Location = 2,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Ubyte4Norm,
                Offset = 16
            };

            var targetDesc = new SDL.GPUColorTargetDescription
            {
                Format = SDL.GetGPUSwapchainTextureFormat(_ctx!.Device, _ctx.Window),
                BlendState = new SDL.GPUColorTargetBlendState
                {
                    EnableBlend = true,
                    SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                    DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                    ColorBlendOp = SDL.GPUBlendOp.Add,
                    SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                    DstAlphaBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                    AlphaBlendOp = SDL.GPUBlendOp.Add,
                    ColorWriteMask = SDL.GPUColorComponentFlags.R | SDL.GPUColorComponentFlags.G |
                                     SDL.GPUColorComponentFlags.B | SDL.GPUColorComponentFlags.A
                }
            };

            var info = new SDL.GPUGraphicsPipelineCreateInfo
            {
                VertexShader = vertexShader,
                FragmentShader = fragmentShader,
                VertexInputState = new SDL.GPUVertexInputState
                {
                    VertexBufferDescriptions = (IntPtr)(&vertexBufferDesc),
                    NumVertexBuffers = 1,
                    VertexAttributes = (IntPtr)attributes,
                    NumVertexAttributes = 3
                },
                PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                RasterizerState = new SDL.GPURasterizerState
                {
                    FillMode = SDL.GPUFillMode.Fill,
                    CullMode = SDL.GPUCullMode.None,
                    FrontFace = SDL.GPUFrontFace.CounterClockwise
                },
                MultisampleState = new SDL.GPUMultisampleState
                {
                    SampleCount = SDL.GPUSampleCount.SampleCount1
                },
                DepthStencilState = new SDL.GPUDepthStencilState
                {
                    EnableDepthTest = false,
                    EnableDepthWrite = false
                },
                TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo
                {
                    ColorTargetDescriptions = (IntPtr)(&targetDesc),
                    NumColorTargets = 1,
                    HasDepthStencilTarget = false
                }
            };

            _pipeline = Assert.SdlPointer(SDL.CreateGPUGraphicsPipeline(_ctx.Device, in info));
        }
        finally
        {
            SDL.ReleaseGPUShader(_ctx!.Device, vertexShader);
            SDL.ReleaseGPUShader(_ctx.Device, fragmentShader);
        }
    }
    
    internal static void ProcessEvent(SDL.Event e)
    {
        var eventType = (SDL.EventType)e.Type;

        if (eventType == SDL.EventType.KeyDown && e.Key.Key == ToggleKey)
        {
            if (e.Key.Mod == SDL.Keymod.LShift)
                Input.MouseCaptured = !Input.MouseCaptured;
            else
                IsVisible = !IsVisible;
            
            return;
        }

        if (!IsVisible || _imguiContext == IntPtr.Zero)
            return;

        ImGui.SetCurrentContext(_imguiContext);
        var io = ImGui.GetIO();

        switch (eventType)
        {
            case SDL.EventType.MouseMotion:
                io.AddMousePosEvent(e.Motion.X, e.Motion.Y);
                break;
            case SDL.EventType.MouseButtonDown:
            case SDL.EventType.MouseButtonUp:
                int button = e.Button.Button switch
                {
                    1 => 0, // Left
                    3 => 1, // Right
                    2 => 2, // Middle
                    _ => -1
                };
                io.AddMouseButtonEvent(Math.Min(0, button), eventType == SDL.EventType.MouseButtonDown);
                break;
            case SDL.EventType.MouseWheel:
                io.AddMouseWheelEvent(e.Wheel.X, e.Wheel.Y);
                break;
        }
    }

    internal static void Render(IntPtr command, IntPtr swapchain, int width, int height)
    {
        if (!IsVisible || _ctx == null || _imguiContext == IntPtr.Zero || _pipeline == IntPtr.Zero || width <= 0 || height <= 0)
            return;

        ImGui.SetCurrentContext(_imguiContext);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(width, height);
        float dt = (float)Game.CurrentWorld.DeltaTime;
        io.DeltaTime = dt > 0.0f ? dt : (1.0f / 60.0f);

        ImGui.NewFrame();
        Draw(io);
        ImGui.Render();

        var drawData = ImGui.GetDrawData();
        if (drawData.CmdListsCount == 0 || drawData.TotalVtxCount == 0 || drawData.TotalIdxCount == 0)
            return;

        // Mandatory upload pass before starting the GPU render pass.
        PrepareDrawData(drawData, command);

        var target = new SDL.GPUColorTargetInfo
        {
            Texture = swapchain,
            LoadOp = SDL.GPULoadOp.Load,
            StoreOp = SDL.GPUStoreOp.Store
        };

        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(command, (IntPtr)(&target), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _pipeline);

        var viewport = new SDL.GPUViewport
        {
            X = 0,
            Y = 0,
            W = width,
            H = height,
            MinDepth = 0.0f,
            MaxDepth = 1.0f
        };
        SDL.SetGPUViewport(pass, in viewport);

        float L = drawData.DisplayPos.X;
        float R = drawData.DisplayPos.X + drawData.DisplaySize.X;
        float T = drawData.DisplayPos.Y;
        float B = drawData.DisplayPos.Y + drawData.DisplaySize.Y;
        Matrix4x4 projection = new(
            2.0f / (R - L), 0.0f, 0.0f, 0.0f,
            0.0f, 2.0f / (T - B), 0.0f, 0.0f,
            0.0f, 0.0f, 0.5f, 0.0f,
            (R + L) / (L - R), (T + B) / (B - T), 0.5f, 1.0f
        );
        SDL.PushGPUVertexUniformData(command, 0, (IntPtr)(&projection), (uint)sizeof(Matrix4x4));

        SDL.BindGPUVertexBuffers(pass, 0, [new SDL.GPUBufferBinding { Buffer = _vertexBuffer }], 1);
        var indexBinding = new SDL.GPUBufferBinding { Buffer = _indexBuffer };
        SDL.BindGPUIndexBuffer(pass, in indexBinding, SDL.GPUIndexElementSize.IndexElementSize16Bit);
        SDL.BindGPUFragmentSamplers(pass, 0, [_fontTexture!.Binding], 1);

        Vector2 clipOff = drawData.DisplayPos;
        int globalVtxOffset = 0;
        int globalIdxOffset = 0;

        for (int n = 0; n < drawData.CmdListsCount; n++)
        {
            var cmdList = drawData.CmdLists[n];
            for (int i = 0; i < cmdList.CmdBuffer.Size; i++)
            {
                var pcmd = cmdList.CmdBuffer[i];
                if (pcmd.UserCallback != IntPtr.Zero)
                    continue;

                int clipX = (int)MathF.Max(0, pcmd.ClipRect.X - clipOff.X);
                int clipY = (int)MathF.Max(0, pcmd.ClipRect.Y - clipOff.Y);
                int clipW = (int)MathF.Min(width, pcmd.ClipRect.Z - clipOff.X) - clipX;
                int clipH = (int)MathF.Min(height, pcmd.ClipRect.W - clipOff.Y) - clipY;
                if (clipW <= 0 || clipH <= 0)
                    continue;

                var scissor = new SDL.Rect { X = clipX, Y = clipY, W = clipW, H = clipH };
                SDL.SetGPUScissor(pass, in scissor);
                SDL.DrawGPUIndexedPrimitives(
                    pass,
                    pcmd.ElemCount,
                    1,
                    pcmd.IdxOffset + (uint)globalIdxOffset,
                    (int)pcmd.VtxOffset + globalVtxOffset,
                    0
                );
            }

            globalIdxOffset += cmdList.IdxBuffer.Size;
            globalVtxOffset += cmdList.VtxBuffer.Size;
        }

        SDL.EndGPURenderPass(pass);
    }

    private static void PrepareDrawData(ImDrawDataPtr drawData, IntPtr command)
    {
        uint vertexSize = (uint)(drawData.TotalVtxCount * sizeof(ImDrawVert));
        uint indexSize = (uint)(drawData.TotalIdxCount * sizeof(ushort));

        EnsureBufferAndTransfer(
            ref _vertexBuffer,
            ref _vertexTransferBuffer,
            ref _vertexBufferSize,
            vertexSize,
            SDL.GPUBufferUsageFlags.Vertex
        );
        EnsureBufferAndTransfer(
            ref _indexBuffer,
            ref _indexTransferBuffer,
            ref _indexBufferSize,
            indexSize,
            SDL.GPUBufferUsageFlags.Index
        );

        var vtxPtr = (byte*)Assert.SdlPointer(SDL.MapGPUTransferBuffer(_ctx!.Device, _vertexTransferBuffer, true));
        var idxPtr = (byte*)Assert.SdlPointer(SDL.MapGPUTransferBuffer(_ctx.Device, _indexTransferBuffer, true));

        uint vtxCursor = 0;
        uint idxCursor = 0;
        for (int n = 0; n < drawData.CmdListsCount; n++)
        {
            var cmdList = drawData.CmdLists[n];
            uint vBytes = (uint)(cmdList.VtxBuffer.Size * sizeof(ImDrawVert));
            uint iBytes = (uint)(cmdList.IdxBuffer.Size * sizeof(ushort));

            Buffer.MemoryCopy((void*)cmdList.VtxBuffer.Data, vtxPtr + vtxCursor, vBytes, vBytes);
            Buffer.MemoryCopy((void*)cmdList.IdxBuffer.Data, idxPtr + idxCursor, iBytes, iBytes);

            vtxCursor += vBytes;
            idxCursor += iBytes;
        }

        SDL.UnmapGPUTransferBuffer(_ctx.Device, _vertexTransferBuffer);
        SDL.UnmapGPUTransferBuffer(_ctx.Device, _indexTransferBuffer);

        var copyPass = Assert.SdlPointer(SDL.BeginGPUCopyPass(command));

        var vtxSrc = new SDL.GPUTransferBufferLocation { TransferBuffer = _vertexTransferBuffer, Offset = 0 };
        var vtxDst = new SDL.GPUBufferRegion { Buffer = _vertexBuffer, Offset = 0, Size = vertexSize };
        SDL.UploadToGPUBuffer(copyPass, in vtxSrc, in vtxDst, true);

        var idxSrc = new SDL.GPUTransferBufferLocation { TransferBuffer = _indexTransferBuffer, Offset = 0 };
        var idxDst = new SDL.GPUBufferRegion { Buffer = _indexBuffer, Offset = 0, Size = indexSize };
        SDL.UploadToGPUBuffer(copyPass, in idxSrc, in idxDst, true);

        SDL.EndGPUCopyPass(copyPass);
    }
    private static void EnsureBufferAndTransfer(
        ref IntPtr buffer,
        ref IntPtr transferBuffer,
        ref uint currentSize,
        uint requiredSize,
        SDL.GPUBufferUsageFlags usage)
    {
        if (buffer != IntPtr.Zero && transferBuffer != IntPtr.Zero && currentSize >= requiredSize)
            return;

        ReleaseBuffer(ref buffer);
        ReleaseTransferBuffer(ref transferBuffer);

        uint newSize = Math.Max(requiredSize + 5000, 16384);
        var bufInfo = new SDL.GPUBufferCreateInfo { Usage = usage, Size = newSize };
        buffer = Assert.SdlPointer(SDL.CreateGPUBuffer(_ctx!.Device, in bufInfo));

        var transferInfo = new SDL.GPUTransferBufferCreateInfo
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = newSize
        };
        transferBuffer = Assert.SdlPointer(SDL.CreateGPUTransferBuffer(_ctx.Device, in transferInfo));
        currentSize = newSize;
    }
    
    private static void ReleaseBuffer(ref IntPtr buffer)
    {
        if (buffer != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_ctx!.Device, buffer);
            buffer = IntPtr.Zero;
        }
    }
    private static void ReleaseTransferBuffer(ref IntPtr transferBuffer)
    {
        if (transferBuffer != IntPtr.Zero)
        {
            SDL.ReleaseGPUTransferBuffer(_ctx!.Device, transferBuffer);
            transferBuffer = IntPtr.Zero;
        }
    }
}
#endif
