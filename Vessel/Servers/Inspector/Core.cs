// Mostly copy & pasted from: https://github.com/ocornut/imgui/blob/master/examples/example_sdl3_sdlgpu3/main.cpp

using System.Numerics;
using ImGuiNET;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static unsafe partial class InspectorServer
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

    private static bool _textInputActive;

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
            StopTextInput();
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
            {
                InputServer.MouseCaptured = !InputServer.MouseCaptured;
            }
            else
            {
                IsVisible = !IsVisible;
                if (!IsVisible) StopTextInput();
            }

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
                    4 => 3, // X1
                    5 => 4, // X2
                    _ => -1
                };
                if (button >= 0)
                    io.AddMouseButtonEvent(button, eventType == SDL.EventType.MouseButtonDown);
                break;
            case SDL.EventType.MouseWheel:
                io.AddMouseWheelEvent(e.Wheel.X, e.Wheel.Y);
                break;
            case SDL.EventType.KeyDown:
            case SDL.EventType.KeyUp:
                UpdateKeyModifiers(io, e.Key.Mod);
                var key = MapKeycodeToImGuiKey(e.Key.Key);
                if (key != ImGuiKey.None)
                    io.AddKeyEvent(key, eventType == SDL.EventType.KeyDown);
                break;
            case SDL.EventType.TextInput:
                if (e.Text.Text != IntPtr.Zero)
                    ImGuiNative.ImGuiIO_AddInputCharactersUTF8(io.NativePtr, (byte*)e.Text.Text);
                break;
            case SDL.EventType.WindowFocusGained:
                io.AddFocusEvent(true);
                break;
            case SDL.EventType.WindowFocusLost:
                io.AddFocusEvent(false);
                break;
        }
    }

    private static void UpdateTextInput(ImGuiIOPtr io)
    {
        if (_ctx == null)
            return;

        if (io.WantTextInput && !_textInputActive)
        {
            SDL.StartTextInput(_ctx.Window);
            _textInputActive = true;
        }
        else if (!io.WantTextInput && _textInputActive)
        {
            StopTextInput();
        }
    }

    private static void StopTextInput()
    {
        if (_ctx != null && _textInputActive)
        {
            SDL.StopTextInput(_ctx.Window);
            _textInputActive = false;
        }
    }

    private static void UpdateKeyModifiers(ImGuiIOPtr io, SDL.Keymod mod)
    {
        io.AddKeyEvent(ImGuiKey.ModCtrl, (mod & SDL.Keymod.Ctrl) != 0);
        io.AddKeyEvent(ImGuiKey.ModShift, (mod & SDL.Keymod.Shift) != 0);
        io.AddKeyEvent(ImGuiKey.ModAlt, (mod & SDL.Keymod.Alt) != 0);
        io.AddKeyEvent(ImGuiKey.ModSuper, (mod & SDL.Keymod.GUI) != 0);
    }

    private static ImGuiKey MapKeycodeToImGuiKey(SDL.Keycode key) => key switch
    {
        SDL.Keycode.Tab => ImGuiKey.Tab,
        SDL.Keycode.Left => ImGuiKey.LeftArrow,
        SDL.Keycode.Right => ImGuiKey.RightArrow,
        SDL.Keycode.Up => ImGuiKey.UpArrow,
        SDL.Keycode.Down => ImGuiKey.DownArrow,
        SDL.Keycode.Pageup => ImGuiKey.PageUp,
        SDL.Keycode.Pagedown => ImGuiKey.PageDown,
        SDL.Keycode.Home => ImGuiKey.Home,
        SDL.Keycode.End => ImGuiKey.End,
        SDL.Keycode.Insert => ImGuiKey.Insert,
        SDL.Keycode.Delete => ImGuiKey.Delete,
        SDL.Keycode.Backspace => ImGuiKey.Backspace,
        SDL.Keycode.Space => ImGuiKey.Space,
        SDL.Keycode.Return => ImGuiKey.Enter,
        SDL.Keycode.Escape => ImGuiKey.Escape,
        SDL.Keycode.Apostrophe => ImGuiKey.Apostrophe,
        SDL.Keycode.Comma => ImGuiKey.Comma,
        SDL.Keycode.Minus => ImGuiKey.Minus,
        SDL.Keycode.Period => ImGuiKey.Period,
        SDL.Keycode.Slash => ImGuiKey.Slash,
        SDL.Keycode.Semicolon => ImGuiKey.Semicolon,
        SDL.Keycode.Equals => ImGuiKey.Equal,
        SDL.Keycode.LeftBracket => ImGuiKey.LeftBracket,
        SDL.Keycode.Backslash => ImGuiKey.Backslash,
        SDL.Keycode.RightBracket => ImGuiKey.RightBracket,
        SDL.Keycode.Grave => ImGuiKey.GraveAccent,
        SDL.Keycode.Capslock => ImGuiKey.CapsLock,
        SDL.Keycode.ScrollLock => ImGuiKey.ScrollLock,
        SDL.Keycode.NumLockClear => ImGuiKey.NumLock,
        SDL.Keycode.PrintScreen => ImGuiKey.PrintScreen,
        SDL.Keycode.Pause => ImGuiKey.Pause,
        SDL.Keycode.Kp0 => ImGuiKey.Keypad0,
        SDL.Keycode.Kp1 => ImGuiKey.Keypad1,
        SDL.Keycode.Kp2 => ImGuiKey.Keypad2,
        SDL.Keycode.Kp3 => ImGuiKey.Keypad3,
        SDL.Keycode.Kp4 => ImGuiKey.Keypad4,
        SDL.Keycode.Kp5 => ImGuiKey.Keypad5,
        SDL.Keycode.Kp6 => ImGuiKey.Keypad6,
        SDL.Keycode.Kp7 => ImGuiKey.Keypad7,
        SDL.Keycode.Kp8 => ImGuiKey.Keypad8,
        SDL.Keycode.Kp9 => ImGuiKey.Keypad9,
        SDL.Keycode.KpPeriod => ImGuiKey.KeypadDecimal,
        SDL.Keycode.KpDivide => ImGuiKey.KeypadDivide,
        SDL.Keycode.KpMultiply => ImGuiKey.KeypadMultiply,
        SDL.Keycode.KpMinus => ImGuiKey.KeypadSubtract,
        SDL.Keycode.KpPlus => ImGuiKey.KeypadAdd,
        SDL.Keycode.KpEnter => ImGuiKey.KeypadEnter,
        SDL.Keycode.KpEquals => ImGuiKey.KeypadEqual,
        SDL.Keycode.LCtrl => ImGuiKey.LeftCtrl,
        SDL.Keycode.LShift => ImGuiKey.LeftShift,
        SDL.Keycode.LAlt => ImGuiKey.LeftAlt,
        SDL.Keycode.LGUI => ImGuiKey.LeftSuper,
        SDL.Keycode.RCtrl => ImGuiKey.RightCtrl,
        SDL.Keycode.RShift => ImGuiKey.RightShift,
        SDL.Keycode.RAlt => ImGuiKey.RightAlt,
        SDL.Keycode.RGUI => ImGuiKey.RightSuper,
        SDL.Keycode.Application => ImGuiKey.Menu,
        SDL.Keycode.Alpha0 => ImGuiKey._0,
        SDL.Keycode.Alpha1 => ImGuiKey._1,
        SDL.Keycode.Alpha2 => ImGuiKey._2,
        SDL.Keycode.Alpha3 => ImGuiKey._3,
        SDL.Keycode.Alpha4 => ImGuiKey._4,
        SDL.Keycode.Alpha5 => ImGuiKey._5,
        SDL.Keycode.Alpha6 => ImGuiKey._6,
        SDL.Keycode.Alpha7 => ImGuiKey._7,
        SDL.Keycode.Alpha8 => ImGuiKey._8,
        SDL.Keycode.Alpha9 => ImGuiKey._9,
        SDL.Keycode.A => ImGuiKey.A,
        SDL.Keycode.B => ImGuiKey.B,
        SDL.Keycode.C => ImGuiKey.C,
        SDL.Keycode.D => ImGuiKey.D,
        SDL.Keycode.E => ImGuiKey.E,
        SDL.Keycode.F => ImGuiKey.F,
        SDL.Keycode.G => ImGuiKey.G,
        SDL.Keycode.H => ImGuiKey.H,
        SDL.Keycode.I => ImGuiKey.I,
        SDL.Keycode.J => ImGuiKey.J,
        SDL.Keycode.K => ImGuiKey.K,
        SDL.Keycode.L => ImGuiKey.L,
        SDL.Keycode.M => ImGuiKey.M,
        SDL.Keycode.N => ImGuiKey.N,
        SDL.Keycode.O => ImGuiKey.O,
        SDL.Keycode.P => ImGuiKey.P,
        SDL.Keycode.Q => ImGuiKey.Q,
        SDL.Keycode.R => ImGuiKey.R,
        SDL.Keycode.S => ImGuiKey.S,
        SDL.Keycode.T => ImGuiKey.T,
        SDL.Keycode.U => ImGuiKey.U,
        SDL.Keycode.V => ImGuiKey.V,
        SDL.Keycode.W => ImGuiKey.W,
        SDL.Keycode.X => ImGuiKey.X,
        SDL.Keycode.Y => ImGuiKey.Y,
        SDL.Keycode.Z => ImGuiKey.Z,
        SDL.Keycode.F1 => ImGuiKey.F1,
        SDL.Keycode.F2 => ImGuiKey.F2,
        SDL.Keycode.F3 => ImGuiKey.F3,
        SDL.Keycode.F4 => ImGuiKey.F4,
        SDL.Keycode.F5 => ImGuiKey.F5,
        SDL.Keycode.F6 => ImGuiKey.F6,
        SDL.Keycode.F7 => ImGuiKey.F7,
        SDL.Keycode.F8 => ImGuiKey.F8,
        SDL.Keycode.F9 => ImGuiKey.F9,
        SDL.Keycode.F10 => ImGuiKey.F10,
        SDL.Keycode.F11 => ImGuiKey.F11,
        SDL.Keycode.F12 => ImGuiKey.F12,
        SDL.Keycode.F13 => ImGuiKey.F13,
        SDL.Keycode.F14 => ImGuiKey.F14,
        SDL.Keycode.F15 => ImGuiKey.F15,
        SDL.Keycode.F16 => ImGuiKey.F16,
        SDL.Keycode.F17 => ImGuiKey.F17,
        SDL.Keycode.F18 => ImGuiKey.F18,
        SDL.Keycode.F19 => ImGuiKey.F19,
        SDL.Keycode.F20 => ImGuiKey.F20,
        SDL.Keycode.F21 => ImGuiKey.F21,
        SDL.Keycode.F22 => ImGuiKey.F22,
        SDL.Keycode.F23 => ImGuiKey.F23,
        SDL.Keycode.F24 => ImGuiKey.F24,
        SDL.Keycode.AcBack => ImGuiKey.AppBack,
        SDL.Keycode.AcForward => ImGuiKey.AppForward,
        _ => ImGuiKey.None
    };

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
        
        DrawMenuBar(io);
        DrawStatusBar(io);
        
        DrawSettings(io);
        DrawInspector(io);
        DrawLogger(io);
        DrawMonitor(io);
        
        ImGui.Render();
        UpdateTextInput(io);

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
