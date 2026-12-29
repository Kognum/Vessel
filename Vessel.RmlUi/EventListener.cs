using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public abstract class EventListener : IDisposable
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

    protected unsafe EventListener()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new RmlEventListenerCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            ProcessEvent = &OnProcessEvent,
            OnAttach = IsOverridden(type, nameof(OnAttach)) ? &OnAttachNative : null,
            OnDetach = IsOverridden(type, nameof(OnDetach)) ? &OnDetachNative : null,
        };
        _nativeHandle = NativeMethods.rml_event_listener_create(&callbacks);
    }

    public abstract void ProcessEvent(Event e);
    public virtual void OnAttach(Element element) { }
    public virtual void OnDetach(Element element) { }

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
            NativeMethods.rml_event_listener_destroy(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~EventListener()
    {
        Dispose(false);
    }

    private static bool IsOverridden(Type type, string methodName)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method is not null && method.DeclaringType != typeof(EventListener);
    }

    private static EventListener? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as EventListener;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnProcessEvent(nint userData, nint ev)
    {
        try
        {
            GetInstance(userData)?.ProcessEvent(new Event(ev));
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAttachNative(nint userData, nint element)
    {
        try
        {
            if (element != 0)
                GetInstance(userData)?.OnAttach(new Element(element));
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDetachNative(nint userData, nint element)
    {
        try
        {
            if (element != 0)
                GetInstance(userData)?.OnDetach(new Element(element));
        }
        catch { }
    }
}
