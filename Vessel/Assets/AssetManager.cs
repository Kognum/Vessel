using System.IO.Compression;

namespace Vessel.Assets;

public static class AssetManager
{
    private static readonly string RootDir =
        AppContext.GetData("EntryPointFileDirectoryPath") as string
        ?? AppContext.BaseDirectory;

    private static readonly string ResourcesDir = Path.Combine(RootDir, "Resources");
    private static readonly string ResourcesZip = Path.Combine(RootDir, "Resources.zip"); // replace l8r with a cooler extension like pck, pk3 or sum

    private static ZipArchive? _zip;

    public static byte[] LoadRaw(string virtualPath)
    {
        var diskPath = GetDiskPath(virtualPath);
        if (diskPath is not null)
        {
            return File.ReadAllBytes(diskPath);
        }

        if (File.Exists(ResourcesZip))
        {
            if (_zip is null) _zip = ZipFile.OpenRead(ResourcesZip);
            var entry = _zip.GetEntry(NormalizePath(virtualPath, forZips: true));
            if (entry != null)
            {
                using var stream = entry.Open();
                using var destination = new MemoryStream((int)entry.Length);
                stream.CopyTo(destination);
                return destination.ToArray();
            }
        }

        throw new FileNotFoundException($"Asset not found.", virtualPath);
    }

    // TODO async loading

    public static bool Exists(string virtualPath)
    {
        string diskPath = Path.Combine(ResourcesDir, NormalizePath(virtualPath, forZips: false));
        if (File.Exists(diskPath))
        {
            return true;
        }

        if (File.Exists(ResourcesZip))
        {
            if (_zip is null) _zip = ZipFile.OpenRead(ResourcesZip);
            return _zip.GetEntry(NormalizePath(virtualPath, forZips: true)) != null;
        }
        
        return false;
    }

    public static string NormalizePath(string path, bool forZips = false)
    {
        path = path
            .Replace('\\', '/')
            .TrimStart('/');

        if (!forZips)
            return path.Replace('/', Path.DirectorySeparatorChar);
        else
            return path;
    }
    public static string? GetDiskPath(string virtualPath)
    {
        string normalizedPath = NormalizePath(virtualPath);
        string diskPath = Path.Combine(ResourcesDir, normalizedPath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(diskPath) ? diskPath : null;
    }
}