#if DEBUG

using ImGuiNET;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static void Draw(ImGuiIOPtr io)
    {
        DrawMenuBar(io);
        DrawStatusBar(io);
        
        DrawSettings(io);
        DrawInspector(io);
        DrawLogger(io);
        DrawMonitor(io);
    }
}

#endif