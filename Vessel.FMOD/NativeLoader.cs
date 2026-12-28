using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vessel.FMOD;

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
        string fileName;

        if (OperatingSystem.IsWindows())
        {
            rid = "win-x64";
            fileName = $"{baseName}.dll";
        }
        else if (OperatingSystem.IsLinux())
        {
            rid = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => "linux-arm64",
                Architecture.Arm => "linux-arm",
                _ => "linux-x64"
            };
            fileName = baseName.StartsWith("lib", StringComparison.Ordinal) ? $"{baseName}.so" : $"lib{baseName}.so";
        }
        else if (OperatingSystem.IsMacOS())
        {
            rid = "osx";
            fileName = baseName.StartsWith("lib", StringComparison.Ordinal) ? $"{baseName}.dylib" : $"lib{baseName}.dylib";
        }
        else
        {
            return IntPtr.Zero;
        }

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
