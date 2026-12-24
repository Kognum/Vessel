#if DEBUG

using System.Numerics;
using ImGuiNET;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static bool _showLogger = false;
    private static void DrawLogger(ImGuiIOPtr io)
    {
        if (!_showLogger) return;

        ImGui.SetNextWindowPos(new Vector2(18f, 548f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(971f, 126f), ImGuiCond.FirstUseEver);

        if (ImGui.Begin("Logger", ref _showLogger))
        {
            if (ImGui.BeginChild("LogScroll"))
            {
                foreach (var line in Log.GetHistory().Split('\n'))
                {
                    Vector4 color = line switch
                    {
                        _ when line.StartsWith("ERROR:") => new Vector4(Helper.Color.Red, 1f),
                        _ when line.StartsWith("WARNING:") => new Vector4(Helper.Color.Yellow, 1f),
                        _ when line.StartsWith("DEBUG:") => new Vector4(Helper.Color.Purple, 1f),
                        _ => new Vector4(Helper.Color.White, 1f)
                    };

                    ImGui.PushStyleColor(ImGuiCol.Text, color);
                    ImGui.TextUnformatted(line);
                    ImGui.PopStyleColor();
                }

                if (ImGui.GetScrollY() >= ImGui.GetScrollMaxY())
                    ImGui.SetScrollHereY(1.0f);
            }
            ImGui.EndChild();
        }
        ImGui.End();
    }
}

#endif