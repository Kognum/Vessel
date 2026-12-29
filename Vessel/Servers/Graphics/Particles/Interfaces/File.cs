using Vessel.Assets;
using Efk = Vessel.Effekseer;

namespace Vessel.Servers.Graphics.Particles;

internal sealed class ParticleFileInterface : Efk.FileInterface
{
    private sealed class OpenFile
    {
        public readonly byte[] Data;
        public int Position;

        public OpenFile(byte[] data)
        {
            Data = data;
            Position = 0;
        }
    }

    private readonly Dictionary<nuint, OpenFile> _openFiles = new();
    private nuint _nextHandle = 1;

    internal string ActiveRootPath = "..";

    public override nuint OpenRead(string path)
    {
        if (!TryReadAllBytes(path, out byte[]? data) || data is null)
            return 0;

        nuint handle = _nextHandle++;
        _openFiles[handle] = new OpenFile(data);
        return handle;
    }

    public override void CloseRead(nuint reader) => _openFiles.Remove(reader);

    public override nuint Read(nuint reader, Span<byte> buffer)
    {
        if (!_openFiles.TryGetValue(reader, out OpenFile? open))
            return 0;

        int remaining = open.Data.Length - open.Position;
        if (remaining <= 0)
            return 0;

        int toRead = Math.Min(buffer.Length, remaining);
        open.Data.AsSpan(open.Position, toRead).CopyTo(buffer);
        open.Position += toRead;
        return (nuint)toRead;
    }

    public override void SeekRead(nuint reader, int position)
    {
        if (!_openFiles.TryGetValue(reader, out OpenFile? open))
            return;

        open.Position = Math.Clamp(position, 0, open.Data.Length);
    }

    public override int GetPositionRead(nuint reader) =>
        _openFiles.TryGetValue(reader, out OpenFile? open) ? open.Position : 0;

    public override nuint GetLengthRead(nuint reader) =>
        _openFiles.TryGetValue(reader, out OpenFile? open) ? (nuint)open.Data.Length : 0;

    private bool TryReadAllBytes(string path, out byte[]? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string normalized = StripScheme(path).Replace('\\', '/');
        string root = (ActiveRootPath ?? string.Empty).Replace('\\', '/').TrimEnd('/');

        if (!string.IsNullOrWhiteSpace(root) && root != "." && root != "..")
        {
            string combined = CombineVirtualPath(root, normalized);
            if (TryLoadAssetOrFile(combined, out data))
                return true;
        }

        if (TryLoadAsset(normalized, out data))
            return true;

        if (root == ".." || root.StartsWith("../", StringComparison.Ordinal))
        {
            string diskRelative = Path.Combine(root, normalized);
            if (File.Exists(diskRelative))
            {
                data = File.ReadAllBytes(diskRelative);
                return true;
            }
        }

        if (File.Exists(normalized))
        {
            data = File.ReadAllBytes(normalized);
            return true;
        }

        if (File.Exists(path))
        {
            data = File.ReadAllBytes(path);
            return true;
        }

        return false;
    }

    private static bool TryLoadAssetOrFile(string path, out byte[]? data)
    {
        if (TryLoadAsset(path, out data))
            return true;

        if (File.Exists(path))
        {
            data = File.ReadAllBytes(path);
            return true;
        }

        return false;
    }

    private static bool TryLoadAsset(string path, out byte[]? data)
    {
        data = null;
        try
        {
            if (AssetManager.Exists(path))
            {
                data = AssetManager.LoadRaw(path);
                return true;
            }
        }
        catch
        {
            // Fall through to filesystem lookup.
        }

        return false;
    }

    private static string StripScheme(string path)
    {
        if (path.StartsWith("asset://", StringComparison.OrdinalIgnoreCase))
            return path["asset://".Length..];
        if (path.StartsWith("memory://", StringComparison.OrdinalIgnoreCase))
            return path["memory://".Length..];
        return path;
    }

    private static string CombineVirtualPath(string root, string rel)
    {
        var segments = new List<string>();
        AppendPathSegments(segments, root);
        AppendPathSegments(segments, rel);
        return string.Join('/', segments);
    }

    private static void AppendPathSegments(List<string> segments, string path)
    {
        foreach (string raw in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw == ".")
                continue;
            if (raw == "..")
            {
                if (segments.Count > 0 && segments[^1] != "..")
                    segments.RemoveAt(segments.Count - 1);
                else
                    segments.Add("..");
            }
            else
            {
                segments.Add(raw);
            }
        }
    }
}
