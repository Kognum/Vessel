using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vessel.RmlUi;

internal static class NativeLoader
{
    private static bool _registered;

#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        if (_registered)
            return;
        _registered = true;

        NativeLibrary.SetDllImportResolver(typeof(NativeLoader).Assembly, ResolveNativeLibrary);
    }

    private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        string baseName = Path.GetFileNameWithoutExtension(libraryName);
        string rid;
        string prefix;
        string extension;

        if (OperatingSystem.IsWindows())
        {
            rid = "win-x64";
            prefix = string.Empty;
            extension = ".dll";
        }
        else if (OperatingSystem.IsLinux())
        {
            rid = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => "linux-arm64",
                Architecture.Arm => "linux-arm",
                _ => "linux-x64"
            };
            prefix = "lib";
            extension = ".so";
        }
        else if (OperatingSystem.IsMacOS())
        {
            rid = "osx";
            prefix = "lib";
            extension = ".dylib";
        }
        else
        {
            return IntPtr.Zero;
        }

        string fileName = baseName.StartsWith(prefix, StringComparison.Ordinal)
            ? $"{baseName}{extension}"
            : $"{prefix}{baseName}{extension}";

        string baseDir = AppContext.BaseDirectory;
        string runtimeDir = Path.Combine(baseDir, "runtimes", rid, "native");

        if (Directory.Exists(runtimeDir))
        {
            if (string.Equals(baseName, "rmlui_c", StringComparison.Ordinal) ||
                string.Equals(baseName, "librmlui_c", StringComparison.Ordinal))
            {
                PreloadDependency(runtimeDir, $"{prefix}rmlui{extension}");
                PreloadDependency(runtimeDir, $"{prefix}rmlui_debugger{extension}");
            }

            string runtimePath = Path.Combine(runtimeDir, fileName);
            if (File.Exists(runtimePath) && NativeLibrary.TryLoad(runtimePath, out IntPtr runtimeHandle))
                return runtimeHandle;
        }

        if (string.Equals(baseName, "rmlui_c", StringComparison.Ordinal) ||
            string.Equals(baseName, "librmlui_c", StringComparison.Ordinal))
        {
            PreloadDependency(baseDir, $"{prefix}rmlui{extension}");
            PreloadDependency(baseDir, $"{prefix}rmlui_debugger{extension}");
        }

        string flatPath = Path.Combine(baseDir, fileName);
        if (File.Exists(flatPath) && NativeLibrary.TryLoad(flatPath, out IntPtr flatHandle))
            return flatHandle;

        return IntPtr.Zero;
    }

    private static void PreloadDependency(string directory, string fileName)
    {
        string path = Path.Combine(directory, fileName);
        if (File.Exists(path))
            NativeLibrary.TryLoad(path, out _);
    }
}
