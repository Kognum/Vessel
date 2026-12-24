#if DEBUG

using System.Numerics;
using System.Reflection;
using ImGuiNET;
using SDL3;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Servers;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    public static Dictionary<string, Action> CustomActions = new ();
    public static List<String> CustomInfo = new ();
    
    private static void DrawMenuBar(ImGuiIOPtr io)
    {
        if (ImGui.BeginMainMenuBar())
        {
            if (ImGui.MenuItem("OPEN SCENE")) RequestSceneLoad();
            if (ImGui.MenuItem("INSPECTOR")) _showInspector = !_showInspector;
            if (ImGui.MenuItem("LOGGER")) _showLogger = !_showLogger;
            if (ImGui.MenuItem("MONITOR")) _showMonitor = !_showMonitor;

            if (CustomActions.Count > 0)
            {
                ImGui.Separator();
                
                foreach (var action in CustomActions)
                    if (ImGui.MenuItem(action.Key)) action.Value.Invoke();
            }
            
            ImGui.EndMainMenuBar();
        }
    }
    private static void RequestSceneLoad()
    {
        var callback = new SDL.DialogFileCallback((IntPtr userdata, IntPtr filelistPtr, int filter) =>
        {
            Assert.SdlCondition(filelistPtr != IntPtr.Zero);
            Log.Info((filter.ToString()));
            
            var list = SDL.PointerToStringArray(filelistPtr) ?? []; // pqp q idiotice eu te odeio c++
            var file = list[0];

            Game.CurrentWorld = GltfReader.Load(file);
        });
        
        var fileFilters = new SDL.DialogFileFilter[] { new("GLFT File", "gltf;glb") };
        SDL.ShowOpenFileDialog(callback, IntPtr.Zero, Game.Window, fileFilters, fileFilters.Length, null, false);
    }
    
    private static void DrawStatusBar(ImGuiIOPtr io)
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(new Vector2(viewport.Pos.X, viewport.Pos.Y + viewport.Size.Y), 
            ImGuiCond.Always, new Vector2(0f, 1f));
        ImGui.SetNextWindowSize(new Vector2(viewport.Size.X, 0f));

        var flags =
            ImGuiWindowFlags.NoDecoration |
            ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoBringToFrontOnFocus |
            ImGuiWindowFlags.NoNavFocus |
            ImGuiWindowFlags.NoScrollbar;

        var drawPipe = () =>
        {
            ImGui.SameLine();
            ImGui.Text(" | ");
            ImGui.SameLine();
        };
            
        if (ImGui.Begin("##StatusBar", flags))
        {
            ImGui.Text($"FPS: {io.Framerate:F1}");
            drawPipe();
            ImGui.Text($"FT: {1000.0f / io.Framerate:F2} ms");
            drawPipe();
            
            float ramMb = Environment.WorkingSet / (1024f * 1024f);
            ImGui.Text($"MEM: {ramMb:F0} MB");
            drawPipe();

            GraphicsServer.GetCurrentCamera(out var camEntity);
            if (camEntity > 0) // because it was throwing when scene didnt had a cam, kind of stupid TODO remove this l8r
                ImGui.Text($"POS: {Game.CurrentWorld.GetComponent<TransformComponent>(camEntity).Position}");
            else
                ImGui.Text("POS: (ORIGIN)");

            if (CustomInfo.Count > 0)
                foreach (var info in CustomInfo)
                {
                    drawPipe();
                    ImGui.Text(info);
                }
            
            var rightText = "";
            rightText += "v" + AppVersion;
            
            float textWidth = ImGui.CalcTextSize(rightText).X;
            ImGui.SameLine(ImGui.GetWindowWidth() - textWidth - ImGui.GetStyle().WindowPadding.X);
            ImGui.Text(rightText);
        }
        ImGui.End();
    }
    private static readonly string AppVersion =
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";
}

#endif