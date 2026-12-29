using System.Text;
using Vessel.Assets;
using Vessel.RmlUi;

namespace Vessel.Servers.Ui;

internal sealed class VesselFileInterface : FileInterface
{
    private sealed class OpenFile
    {
        public readonly byte[] Data;
        public long Position;

        public OpenFile(byte[] data)
        {
            Data = data;
            Position = 0;
        }
    }

    private readonly Dictionary<nuint, OpenFile> _openFiles = new();
    private nuint _nextHandle = 1;

    public override nuint Open(string path)
    {
        if (!TryReadAllBytes(path, out byte[]? data) || data is null)
            return 0;

        nuint handle = _nextHandle++;
        _openFiles[handle] = new OpenFile(data);
        return handle;
    }

    public override void Close(nuint file)
    {
        _openFiles.Remove(file);
    }

    public override nuint Read(Span<byte> buffer, nuint file)
    {
        if (!_openFiles.TryGetValue(file, out OpenFile? open))
            return 0;

        long remaining = open.Data.Length - open.Position;
        if (remaining <= 0)
            return 0;

        int toRead = (int)Math.Min(buffer.Length, remaining);
        open.Data.AsSpan((int)open.Position, toRead).CopyTo(buffer);
        open.Position += toRead;
        return (nuint)toRead;
    }

    public override bool Seek(nuint file, long offset, FileSeekOrigin origin)
    {
        if (!_openFiles.TryGetValue(file, out OpenFile? open))
            return false;

        long target = origin switch
        {
            FileSeekOrigin.Set => offset,
            FileSeekOrigin.Current => open.Position + offset,
            FileSeekOrigin.End => open.Data.Length + offset,
            _ => -1
        };

        if (target < 0 || target > open.Data.Length)
            return false;

        open.Position = target;
        return true;
    }

    public override nuint Tell(nuint file) =>
        _openFiles.TryGetValue(file, out OpenFile? open) ? (nuint)open.Position : 0;

    public override nuint Length(nuint file) =>
        _openFiles.TryGetValue(file, out OpenFile? open) ? (nuint)open.Data.Length : 0;

    public override bool LoadFile(string path, out string data)
    {
        if (TryReadAllBytes(path, out byte[]? bytes) && bytes is not null)
        {
            data = Encoding.UTF8.GetString(bytes);
            return true;
        }

        data = string.Empty;
        return false;
    }

    internal static bool TryReadAllBytes(string path, out byte[]? data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string normalized = StripScheme(path);

        try
        {
            if (AssetManager.Exists(normalized))
            {
                data = AssetManager.LoadRaw(normalized);
                return true;
            }
        }
        catch
        {
            // Fall through to direct filesystem check.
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

    internal static string StripScheme(string path)
    {
        if (path.StartsWith("asset://", StringComparison.OrdinalIgnoreCase))
            return path["asset://".Length..];
        if (path.StartsWith("memory://", StringComparison.OrdinalIgnoreCase))
            return path["memory://".Length..];
        return path;
    }
}
