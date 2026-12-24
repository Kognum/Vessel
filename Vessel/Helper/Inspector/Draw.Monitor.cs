#if DEBUG

using System.Numerics;
using ImGuiNET;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static bool _showMonitor = false;
    
    private static int _sampleOffset = 0;
    private static readonly float[] _frameTimes = new float[120];
    private static readonly float[] _fpsValues = new float[120];
    private static readonly float[] _memoryMb = new float[120];

    private static void DrawMonitor(ImGuiIOPtr io)
    {
        if (!_showMonitor) return;

        int latest = _sampleOffset;
        _fpsValues[latest] = io.Framerate;
        _frameTimes[latest] = io.Framerate > 0f ? 1000f / io.Framerate : 0f;
        _memoryMb[latest] = Environment.WorkingSet / (1024f * 1024f);
        _sampleOffset = (_sampleOffset + 1) % _frameTimes.Length; // turns into ring buffer when overflow happens, cheap

        ImGui.SetNextWindowPos(new Vector2(1008f, 245f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(260f, 433f), ImGuiCond.FirstUseEver);

        if (ImGui.Begin("Monitor", ref _showMonitor))
        {
            var avail = ImGui.GetContentRegionAvail();
            float spacingY = ImGui.GetStyle().ItemSpacing.Y;
            float plotHeight = MathF.Max(40f, (avail.Y - spacingY * 2f) / 3f);
            var plotSize = new Vector2(avail.X, plotHeight);

            ImGui.PlotLines(
                "##FPS",
                ref _fpsValues[0],
                _fpsValues.Length,
                _sampleOffset,
                $"FPS: {_fpsValues[latest]:F1}",
                0f,
                float.MaxValue,
                plotSize
            );
            
            ImGui.PlotLines(
                "##FrameTime",
                ref _frameTimes[0],
                _frameTimes.Length,
                _sampleOffset,
                $"Frame Time: {_frameTimes[latest]:F2} ms",
                0f,
                float.MaxValue,
                plotSize
            );

            ImGui.PlotLines(
                "##Memory",
                ref _memoryMb[0],
                _memoryMb.Length,
                _sampleOffset,
                $"Memory: {_memoryMb[latest]:F1} MB",
                0f,
                float.MaxValue,
                plotSize
            );
        }
        ImGui.End();
    }
}

#endif