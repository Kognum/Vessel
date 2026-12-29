using System.Numerics;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public sealed class Context : IEquatable<Context>
{
    internal nint Handle { get; }

    internal Context(nint handle)
    {
        Handle = handle;
    }

    public string Name => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_context_get_name(Handle));

    public Vector2i Dimensions
    {
        get => NativeMethods.rml_context_get_dimensions(Handle);
        set => NativeMethods.rml_context_set_dimensions(Handle, value);
    }

    public float DensityIndependentPixelRatio
    {
        get => NativeMethods.rml_context_get_dp_ratio(Handle);
        set => NativeMethods.rml_context_set_dp_ratio(Handle, value);
    }

    public int NumDocuments => NativeMethods.rml_context_get_num_documents(Handle);

    public Element? HoverElement => WrapElement(NativeMethods.rml_context_get_hover_element(Handle));
    public Element? FocusElement => WrapElement(NativeMethods.rml_context_get_focus_element(Handle));
    public Element? RootElement => WrapElement(NativeMethods.rml_context_get_root_element(Handle));

    public bool IsMouseInteracting => NativeMethods.rml_context_is_mouse_interacting(Handle);
    public double NextUpdateDelay => NativeMethods.rml_context_get_next_update_delay(Handle);

    public bool Update() => NativeMethods.rml_context_update(Handle);
    public bool Render() => NativeMethods.rml_context_render(Handle);

    public ElementDocument? CreateDocument(string instancerName = "body") =>
        WrapDocument(NativeMethods.rml_context_create_document(Handle, instancerName));

    public ElementDocument? LoadDocument(string documentPath)
    {
        ArgumentNullException.ThrowIfNull(documentPath);
        return WrapDocument(NativeMethods.rml_context_load_document(Handle, documentPath));
    }

    public ElementDocument? LoadDocumentFromMemory(string documentRml, string sourceUrl = "[document from memory]")
    {
        ArgumentNullException.ThrowIfNull(documentRml);
        return WrapDocument(NativeMethods.rml_context_load_document_from_memory(Handle, documentRml, sourceUrl));
    }

    public void UnloadDocument(ElementDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        NativeMethods.rml_context_unload_document(Handle, document.DocumentHandle);
    }

    public void UnloadAllDocuments() => NativeMethods.rml_context_unload_all_documents(Handle);

    public void EnableMouseCursor(bool enable) => NativeMethods.rml_context_enable_mouse_cursor(Handle, enable);

    public void ActivateTheme(string themeName, bool activate)
    {
        ArgumentNullException.ThrowIfNull(themeName);
        NativeMethods.rml_context_activate_theme(Handle, themeName, activate);
    }

    public bool IsThemeActive(string themeName)
    {
        ArgumentNullException.ThrowIfNull(themeName);
        return NativeMethods.rml_context_is_theme_active(Handle, themeName);
    }

    public ElementDocument? GetDocument(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return WrapDocument(NativeMethods.rml_context_get_document_by_id(Handle, id));
    }

    public ElementDocument? GetDocument(int index) =>
        WrapDocument(NativeMethods.rml_context_get_document_by_index(Handle, index));

    public Element? GetElementAtPoint(Vector2 point, Element? ignoreElement = null, Element? element = null) =>
        WrapElement(NativeMethods.rml_context_get_element_at_point(Handle, point, ignoreElement?.Handle ?? 0, element?.Handle ?? 0));

    public void PullDocumentToFront(ElementDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        NativeMethods.rml_context_pull_document_to_front(Handle, document.DocumentHandle);
    }

    public void PushDocumentToBack(ElementDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        NativeMethods.rml_context_push_document_to_back(Handle, document.DocumentHandle);
    }

    public void UnfocusDocument(ElementDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        NativeMethods.rml_context_unfocus_document(Handle, document.DocumentHandle);
    }

    public void AddEventListener(string eventName, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(eventName);
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_context_add_event_listener(Handle, eventName, listener.Handle, inCapturePhase);
    }

    public void RemoveEventListener(string eventName, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(eventName);
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_context_remove_event_listener(Handle, eventName, listener.Handle, inCapturePhase);
    }

    public bool ProcessKeyDown(KeyIdentifier keyIdentifier, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_key_down(Handle, (byte)keyIdentifier, (int)keyModifierState);

    public bool ProcessKeyUp(KeyIdentifier keyIdentifier, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_key_up(Handle, (byte)keyIdentifier, (int)keyModifierState);

    public bool ProcessTextInput(uint codepoint) =>
        NativeMethods.rml_context_process_text_input_char(Handle, codepoint);

    public bool ProcessTextInput(char character) =>
        NativeMethods.rml_context_process_text_input_char(Handle, character);

    public bool ProcessTextInput(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return NativeMethods.rml_context_process_text_input_string(Handle, text);
    }

    public bool ProcessMouseMove(int x, int y, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_mouse_move(Handle, x, y, (int)keyModifierState);

    public bool ProcessMouseButtonDown(int buttonIndex, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_mouse_button_down(Handle, buttonIndex, (int)keyModifierState);

    public bool ProcessMouseButtonUp(int buttonIndex, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_mouse_button_up(Handle, buttonIndex, (int)keyModifierState);

    public bool ProcessMouseWheel(Vector2 wheelDelta, KeyModifier keyModifierState = KeyModifier.None) =>
        NativeMethods.rml_context_process_mouse_wheel(Handle, wheelDelta, (int)keyModifierState);

    public bool ProcessMouseLeave() => NativeMethods.rml_context_process_mouse_leave(Handle);

    public void SetDefaultScrollBehavior(ScrollBehavior scrollBehavior, float speedFactor = 1.0f) =>
        NativeMethods.rml_context_set_default_scroll_behavior(Handle, (int)scrollBehavior, speedFactor);

    public void RequestNextUpdate(double delay) => NativeMethods.rml_context_request_next_update(Handle, delay);

    public bool Equals(Context? other) => other is not null && Handle == other.Handle;
    public override bool Equals(object? obj) => Equals(obj as Context);
    public override int GetHashCode() => Handle.GetHashCode();

    public static bool operator ==(Context? left, Context? right) => Equals(left, right);
    public static bool operator !=(Context? left, Context? right) => !Equals(left, right);

    private static Element? WrapElement(nint handle) => handle == 0 ? null : new Element(handle);
    private static ElementDocument? WrapDocument(nint handle) => handle == 0 ? null : new ElementDocument(handle);
}
