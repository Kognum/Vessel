using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.RmlUi;
using Vessel.Servers.Ui;

namespace Vessel.Servers;

public static partial class UiServer
{
    private static IntPtr _window;
    private static VesselSystemInterface? _systemInterface;
    private static VesselFileInterface? _fileInterface;
    private static VesselRenderInterface? _renderInterface;
    private static Context? _context;
    private static readonly List<byte[]> _defaultFontBuffers = new();
    private static bool _initialised;

    public static Func<string, string>? Translator { get; set; }

    public static bool DebuggerVisible
    {
        get => _initialised && Debugger.IsVisible();
        set
        {
            if (_initialised)
                Debugger.SetVisible(value);
        }
    }

    public static bool LoadFont(
        string path,
        bool fallbackFace = false,
        FontWeight weight = FontWeight.Auto,
        int faceIndex = 0) =>
        _initialised && Rml.LoadFontFace(path, fallbackFace, weight, faceIndex);

    public static bool LoadFont(
        string path,
        string family,
        FontStyle style,
        FontWeight weight = FontWeight.Auto,
        bool fallbackFace = false,
        int faceIndex = 0) =>
        _initialised && Rml.LoadFontFace(path, family, style, weight, fallbackFace, faceIndex);

    public static void SetTheme(string themeName, bool active) =>
        _context?.ActivateTheme(themeName, active);

    public static bool IsThemeActive(string themeName) =>
        _context?.IsThemeActive(themeName) ?? false;

    public static ElementDocument? GetDocument(Entity entity)
    {
        var world = Game.CurrentWorld;
        if (!world.IsAlive(entity) || !world.HasComponent<UiPageComponent>(entity))
            return null;

        int runtimeId = world.GetComponent<UiPageComponent>(entity).RuntimeId;
        return runtimeId != 0 && _runtimes.TryGetValue(runtimeId, out PageRuntime? runtime)
            ? runtime.Document
            : null;
    }

    internal static void Initialize(GraphicsContext graphicsContext)
    {
        if (_initialised)
            return;

        _window = graphicsContext.Window;
        _systemInterface = new VesselSystemInterface(_window);
        _fileInterface = new VesselFileInterface();
        _renderInterface = new VesselRenderInterface(graphicsContext);

        Rml.SetSystemInterface(_systemInterface);
        Rml.SetFileInterface(_fileInterface);
        Rml.SetRenderInterface(_renderInterface);

        if (!Rml.Initialise())
            throw new InvalidOperationException("Rml.Initialise() failed.");

        _initialised = true;
        LoadDefaultFonts();

        SDL.GetWindowSizeInPixels(_window, out int pixelW, out int pixelH);
        SDL.GetWindowSize(_window, out int logicalW, out _);
        float dpRatio = logicalW > 0 ? (float)pixelW / logicalW : 1.0f;

        _context = Rml.CreateContext("vessel", new Vector2i(Math.Max(1, pixelW), Math.Max(1, pixelH)))
            ?? throw new InvalidOperationException("Rml.CreateContext() failed.");
        _context.DensityIndependentPixelRatio = dpRatio;

        Debugger.Initialise(_context);
    }
    internal static void Cleanup()
    {
        if (!_initialised)
            return;

        DisposeAllRuntimes();

        Debugger.Shutdown();
        if (_context is not null)
        {
            Rml.RemoveContext("vessel");
            _context = null;
        }

        Rml.Shutdown();
        _initialised = false;
        _defaultFontBuffers.Clear();

        _renderInterface?.Dispose();
        _renderInterface = null;

        _fileInterface?.Dispose();
        _fileInterface = null;

        _systemInterface?.Dispose();
        _systemInterface = null;

        _window = IntPtr.Zero;
    }

    internal static void DisposeWorldResources()
    {
        if (!_initialised)
            return;

        DisposeAllRuntimes();
        _context?.Update();
    }

    internal static void ResetPageResources(ref UiPageComponent page)
    {
        page.ResetResources();
    }

    internal static void DisposePageResources(ref UiPageComponent page)
    {
        if (page.RuntimeId != 0)
        {
            DisposeRuntime(page.RuntimeId);
            page.RuntimeId = 0;
        }
    }

    internal static unsafe void Render(IntPtr command, IntPtr swapchain, int width, int height)
    {
        if (!_initialised || _context is null || _renderInterface is null || width <= 0 || height <= 0)
            return;

        if (!HasVisiblePages && !Debugger.IsVisible())
            return;

        _renderInterface.BeginFrame(width, height);
        _context.Render();

        if (!_renderInterface.HasDrawCommands)
            return;

        var target = new SDL.GPUColorTargetInfo
        {
            Texture = swapchain,
            LoadOp = SDL.GPULoadOp.Load,
            StoreOp = SDL.GPUStoreOp.Store
        };

        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(command, (IntPtr)(&target), 1, IntPtr.Zero));
        _renderInterface.FlushToRenderPass(command, pass);
        SDL.EndGPURenderPass(pass);
    }

    internal static void PostRender()
    {
        _renderInterface?.FlushPendingReleases();
    }

    public const string DefaultFontFamily = "Raleway";
    private static void LoadDefaultFonts()
    {
        (string Resource, FontStyle Style, FontWeight Weight, bool Fallback)[] defaultFonts =
        [
            ("Vessel.Resources.raleway_medium.ttf", FontStyle.Normal, FontWeight.Normal, true),
            ("Vessel.Resources.raleway_medium_italic.ttf", FontStyle.Italic, FontWeight.Normal, false),
            ("Vessel.Resources.raleway_bold.ttf", FontStyle.Normal, FontWeight.Bold, false),
            ("Vessel.Resources.raleway_bold_italic.ttf", FontStyle.Italic, FontWeight.Bold, false),
        ];

        var assembly = typeof(UiServer).Assembly;
        foreach (var (resourceName, style, weight, fallback) in defaultFonts)
        {
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                Log.Warning($"RmlUi: Embedded default font resource '{resourceName}' not found.");
                continue;
            }

            // Rml::LoadFontFace keeps the raw memory pointer alive until Rml::Shutdown().
            byte[] buffer = GC.AllocateArray<byte>(checked((int)stream.Length), pinned: true);
            stream.ReadExactly(buffer);

            if (Rml.LoadFontFace(buffer, DefaultFontFamily, style, weight, fallbackFace: fallback))
                _defaultFontBuffers.Add(buffer);
            else
                Log.Warning($"RmlUi: Failed to load embedded default font '{resourceName}'.");
        }
    }
}
