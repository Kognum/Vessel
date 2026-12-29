using System.Numerics;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public readonly struct Event
{
    private readonly nint _handle;

    internal Event(nint handle)
    {
        _handle = handle;
    }

    public EventPhase Phase => (EventPhase)NativeMethods.rml_event_get_phase(_handle);

    public Element? CurrentElement
    {
        get
        {
            nint ptr = NativeMethods.rml_event_get_current_element(_handle);
            return ptr == 0 ? null : new Element(ptr);
        }
    }

    public Element? TargetElement
    {
        get
        {
            nint ptr = NativeMethods.rml_event_get_target_element(_handle);
            return ptr == 0 ? null : new Element(ptr);
        }
    }

    public string Type => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_event_get_type(_handle));

    public EventId Id => (EventId)NativeMethods.rml_event_get_id(_handle);

    public bool IsInterruptible => NativeMethods.rml_event_is_interruptible(_handle);
    public bool IsPropagating => NativeMethods.rml_event_is_propagating(_handle);
    public bool IsImmediatePropagating => NativeMethods.rml_event_is_immediate_propagating(_handle);

    public Vector2 UnprojectedMouseScreenPos => NativeMethods.rml_event_get_unprojected_mouse_screen_pos(_handle);

    public void StopPropagation() => NativeMethods.rml_event_stop_propagation(_handle);
    public void StopImmediatePropagation() => NativeMethods.rml_event_stop_immediate_propagation(_handle);

    public string GetParameter(string key, string defaultValue = "")
    {
        ArgumentNullException.ThrowIfNull(key);
        return NativeMethods.ReadOwnedUtf8(NativeMethods.rml_event_get_parameter_string(_handle, key, defaultValue)) ?? defaultValue;
    }

    public int GetParameter(string key, int defaultValue)
    {
        ArgumentNullException.ThrowIfNull(key);
        return NativeMethods.rml_event_get_parameter_int(_handle, key, defaultValue);
    }

    public float GetParameter(string key, float defaultValue)
    {
        ArgumentNullException.ThrowIfNull(key);
        return NativeMethods.rml_event_get_parameter_float(_handle, key, defaultValue);
    }

    public bool GetParameter(string key, bool defaultValue)
    {
        ArgumentNullException.ThrowIfNull(key);
        return NativeMethods.rml_event_get_parameter_bool(_handle, key, defaultValue);
    }
}
