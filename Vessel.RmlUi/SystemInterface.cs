using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public class SystemInterface : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    public unsafe SystemInterface()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new RmlSystemInterfaceCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            GetElapsedTime = IsOverridden(type, nameof(GetElapsedTime)) ? &OnGetElapsedTime : null,
            TranslateString = IsOverridden(type, nameof(TranslateString)) ? &OnTranslateString : null,
            JoinPath = IsOverridden(type, nameof(JoinPath)) ? &OnJoinPath : null,
            LogMessage = IsOverridden(type, nameof(LogMessage)) ? &OnLogMessage : null,
            SetMouseCursor = IsOverridden(type, nameof(SetMouseCursor)) ? &OnSetMouseCursor : null,
            SetClipboardText = IsOverridden(type, nameof(SetClipboardText)) ? &OnSetClipboardText : null,
            GetClipboardText = IsOverridden(type, nameof(GetClipboardText)) ? &OnGetClipboardText : null,
            ActivateKeyboard = IsOverridden(type, nameof(ActivateKeyboard)) ? &OnActivateKeyboard : null,
            DeactivateKeyboard = IsOverridden(type, nameof(DeactivateKeyboard)) ? &OnDeactivateKeyboard : null,
        };
        _nativeHandle = NativeMethods.rml_system_interface_create(&callbacks);
    }

    public virtual double GetElapsedTime() => 0.0;
    public virtual int TranslateString(string input, out string translated) { translated = input; return 0; }
    public virtual string JoinPath(string documentPath, string path) => path;
    public virtual bool LogMessage(LogType type, string message) => true;
    public virtual void SetMouseCursor(string cursorName) { }
    public virtual void SetClipboardText(string text) { }
    public virtual string GetClipboardText() => string.Empty;
    public virtual void ActivateKeyboard(Vector2 caretPosition, float lineHeight) { }
    public virtual void DeactivateKeyboard() { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.rml_system_interface_destroy(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~SystemInterface()
    {
        Dispose(false);
    }

    private static bool IsOverridden(Type type, string methodName)
    {
        if (type == typeof(SystemInterface))
            return false;
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method is not null && method.DeclaringType != typeof(SystemInterface);
    }

    private static SystemInterface? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as SystemInterface;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static double OnGetElapsedTime(nint userData)
    {
        try
        {
            return GetInstance(userData)?.GetElapsedTime() ?? 0.0;
        }
        catch
        {
            return 0.0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe int OnTranslateString(
        nint userData,
        byte* input,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> setTranslated,
        nint ctx)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            string inputStr = NativeMethods.ReadBorrowedUtf8OrEmpty((nint)input);
            int count = self.TranslateString(inputStr, out string translated);
            NativeMethods.InvokeStringCallback(setTranslated, ctx, translated);
            return count;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnJoinPath(
        nint userData,
        byte* documentPath,
        byte* path,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> setTranslatedPath,
        nint ctx)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return;
            string docStr = NativeMethods.ReadBorrowedUtf8OrEmpty((nint)documentPath);
            string pathStr = NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path);
            string joined = self.JoinPath(docStr, pathStr);
            NativeMethods.InvokeStringCallback(setTranslatedPath, ctx, joined);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte OnLogMessage(nint userData, int type, byte* message)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 1;
            string msgStr = NativeMethods.ReadBorrowedUtf8OrEmpty((nint)message);
            return self.LogMessage((LogType)type, msgStr) ? (byte)1 : (byte)0;
        }
        catch
        {
            return 1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnSetMouseCursor(nint userData, byte* cursorName)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return;
            self.SetMouseCursor(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)cursorName));
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnSetClipboardText(nint userData, byte* text)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return;
            self.SetClipboardText(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)text));
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnGetClipboardText(
        nint userData,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> setText,
        nint ctx)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return;
            NativeMethods.InvokeStringCallback(setText, ctx, self.GetClipboardText());
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnActivateKeyboard(nint userData, Vector2 caretPosition, float lineHeight)
    {
        try
        {
            GetInstance(userData)?.ActivateKeyboard(caretPosition, lineHeight);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDeactivateKeyboard(nint userData)
    {
        try
        {
            GetInstance(userData)?.DeactivateKeyboard();
        }
        catch { }
    }
}
