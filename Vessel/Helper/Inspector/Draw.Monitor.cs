#if DEBUG

using ImGuiNET;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static bool _showMonitor = false;
    private static void DrawMonitor(ImGuiIOPtr io)
    {
        if (!_showMonitor) return;
        
        
    }
}

#endif