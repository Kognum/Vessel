using ImGuiNET;
using SDL3;
using Vessel.Assets;
using Vessel.Helper;

namespace Vessel.Servers;

public static unsafe partial class InspectorServer
{
    public static Dictionary<string, Action> CustomActions = new ();
    
    private static void DrawMenuBar(ImGuiIOPtr io)
    {
        if (ImGui.BeginMainMenuBar())
        {
            if (ImGui.MenuItem("OPEN SCENE")) RequestSceneLoad();
            if (ImGui.MenuItem("SETTINGS")) _showSettings = !_showSettings;
            if (ImGui.MenuItem("INSPECTOR")) _showInspector = !_showInspector;
            if (ImGui.MenuItem("LOGGER")) _showLogger = !_showLogger;
            if (ImGui.MenuItem("MONITOR")) _showMonitor = !_showMonitor;
            // if (ImGui.MenuItem("UI DEBUGGER")) UiServer.DebuggerVisible = !UiServer.DebuggerVisible; // barely useful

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
            
            var list = SDL.PointerToStringArray(filelistPtr) ?? []; // pqp q idiotice eu te odeio c++
            if (list.Length == 0) return; 

            var file = list[0];
            var data = File.ReadAllBytes(file);
            Game.CurrentWorld = GltfReader.Load(data, file);
        });
        
        var fileFilters = new SDL.DialogFileFilter[] { new("GLB File", "glb") };
        SDL.ShowOpenFileDialog(callback, IntPtr.Zero, Game.Window, fileFilters, fileFilters.Length, null, false);
    }
}