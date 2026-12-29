using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vessel.Effekseer;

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
        string runtimePath = Path.Combine(baseDir, "runtimes", rid, "native", fileName);
        if (File.Exists(runtimePath) && NativeLibrary.TryLoad(runtimePath, out IntPtr runtimeHandle))
            return runtimeHandle;

        string flatPath = Path.Combine(baseDir, fileName);
        if (File.Exists(flatPath) && NativeLibrary.TryLoad(flatPath, out IntPtr flatHandle))
            return flatHandle;

        return IntPtr.Zero;
    }
}
