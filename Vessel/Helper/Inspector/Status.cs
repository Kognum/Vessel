#if DEBUG

using System.Numerics;
using System.Reflection;
using ImGuiNET;
using Vessel.Components;
using Vessel.Servers;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    public static List<String> CustomInfo = new ();
    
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
                ImGui.Text($"POS: {Game.CurrentWorld.GetComponent<TransformComponent>(camEntity).Position:F3}");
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