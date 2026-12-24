using Vessel.Helper;

namespace Vessel.Assets;

public static partial class GltfReader
{
    public static bool HotReload = true;

    private const long HotReloadPollIntervalMs = 250;
    private const long HotReloadDebounceMs = 250;

    private static string? _watchedPath;
    private static DateTime _lastWriteTimeUtc;
    private static long _lastFileSize;
    private static long _lastPollTickMs;
    private static long _lastChangeTickMs;
    private static bool _reloadPending;

    internal static void CheckHotReload()
    {
        if (!HotReload)
            return;

        string? path = Game.CurrentWorld.SourcePath;
        if (string.IsNullOrEmpty(path))
        {
            _watchedPath = null;
            _reloadPending = false;
            return;
        }

        long nowMs = System.Environment.TickCount64;
        if (_watchedPath != path)
        {
            _watchedPath = path;
            _reloadPending = false;
            _lastPollTickMs = nowMs;

            if (File.Exists(path))
            {
                var info = new FileInfo(path);
                _lastWriteTimeUtc = info.LastWriteTimeUtc;
                _lastFileSize = info.Length;
            }

            return;
        }

        if (nowMs - _lastPollTickMs < HotReloadPollIntervalMs)
            return;

        _lastPollTickMs = nowMs;

        if (!File.Exists(path))
            return;

        var currentInfo = new FileInfo(path);
        DateTime writeTime = currentInfo.LastWriteTimeUtc;
        long fileSize = currentInfo.Length;

        if (writeTime != _lastWriteTimeUtc || fileSize != _lastFileSize)
        {
            _lastWriteTimeUtc = writeTime;
            _lastFileSize = fileSize;
            _reloadPending = true;
            _lastChangeTickMs = nowMs;
            return;
        }

        if (_reloadPending && nowMs - _lastChangeTickMs >= HotReloadDebounceMs)
        {
            _reloadPending = false;
            try
            {
                Log.Info($"GltfReader: Hot-reloading '{Path.GetFileName(path)}'...");
                Game.CurrentWorld = Load(path);
            }
            catch (Exception ex)
            {
                Log.Warning($"GltfReader: Hot-reload failed for '{path}': {ex.Message}");
            }
        }
    }
}
