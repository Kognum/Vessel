using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public static class EffekseerRuntime
{
    private static Action<LogType, string>? _logger;

    public static int ModelInstanceCount => NativeMethods.efk_get_model_instance_count();

    public static unsafe void SetLogger(Action<LogType, string>? logger)
    {
        _logger = logger;
        if (logger is null)
            NativeMethods.efk_clear_logger();
        else
            NativeMethods.efk_set_logger(&OnLog, 0);
    }

    public static void Log(LogType logType, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        NativeMethods.efk_log((int)logType, message);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnLog(nint userData, int logType, byte* message)
    {
        try
        {
            _logger?.Invoke((LogType)logType, NativeMethods.ReadBorrowedUtf8OrEmpty((nint)message));
        }
        catch { }
    }
}
