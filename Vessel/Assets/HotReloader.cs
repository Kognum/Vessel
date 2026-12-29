using System.Runtime.InteropServices;
using Vessel.Helper;

namespace Vessel.Assets;

public static class HotReloader
{
    private const long HotReloadPollIntervalMs = 250;
    private const long HotReloadDebounceMs = 250;

    private struct WatchedEntry(Action<string> onReload, DateTime lastWriteTimeUtc, long lastFileSize)
    {
        public Action<string> OnReload = onReload;
        public DateTime LastWriteTimeUtc = lastWriteTimeUtc;
        public long LastFileSize = lastFileSize;
        public long LastChangeTickMs;
        public bool ReloadPending;
    }
    private static readonly Dictionary<string, WatchedEntry> _watchedPaths = new();

    public static void WatchFor(string virtualPath, Action<byte[]> onReload)
    {
        onReload(AssetManager.LoadRaw(virtualPath));

        string? diskPath = AssetManager.GetDiskPath(virtualPath);
        if (diskPath is null)
            return;

        var info = new FileInfo(diskPath);
        _watchedPaths[diskPath] = new WatchedEntry(
            _ => onReload(AssetManager.LoadRaw(virtualPath)),
            info.LastWriteTimeUtc,
            info.Length);
    }

    public static void Cleanup() => _watchedPaths.Clear();

    private static long _lastPollTickMs;
    internal static void Step()
    {
        if (_watchedPaths.Count == 0)
            return;

        long nowMs = System.Environment.TickCount64;
        if (nowMs - _lastPollTickMs < HotReloadPollIntervalMs)
            return;

        _lastPollTickMs = nowMs;

        List<(string Path, Action<string> OnReload)>? toReload = null;

        foreach (string path in _watchedPaths.Keys)
        {
            var currentInfo = new FileInfo(path);
            if (!currentInfo.Exists)
                continue;

            ref WatchedEntry entry = ref CollectionsMarshal.GetValueRefOrNullRef(_watchedPaths, path);

            DateTime writeTime = currentInfo.LastWriteTimeUtc;
            long fileSize = currentInfo.Length;

            if (writeTime != entry.LastWriteTimeUtc || fileSize != entry.LastFileSize)
            {
                entry.LastWriteTimeUtc = writeTime;
                entry.LastFileSize = fileSize;
                entry.ReloadPending = true;
                entry.LastChangeTickMs = nowMs;
                continue;
            }

            if (entry.ReloadPending && nowMs - entry.LastChangeTickMs >= HotReloadDebounceMs)
            {
                entry.ReloadPending = false;
                toReload ??= new List<(string, Action<string>)>();
                toReload.Add((path, entry.OnReload));
            }
        }

        if (toReload == null)
            return;

        foreach (var (path, onReload) in toReload)
        {
            try
            {
                Log.Info($"HotReloader: Reloading '{Path.GetFileName(path)}'...");
                onReload(path);
            }
            catch (Exception ex)
            {
                Log.Warning($"HotReloader: Reload failed for '{path}': {ex.Message}");
            }
        }
    }
}