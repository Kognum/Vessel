using System.Numerics;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public class Element : IEquatable<Element>
{
    internal nint Handle { get; }

    internal Element(nint handle)
    {
        Handle = handle;
    }

    public string TagName => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_element_get_tag_name(Handle));

    public string Id
    {
        get => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_element_get_id(Handle));
        set => NativeMethods.rml_element_set_id(Handle, value ?? string.Empty);
    }

    public string ClassNames
    {
        get => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.rml_element_get_class_names(Handle));
        set => NativeMethods.rml_element_set_class_names(Handle, value ?? string.Empty);
    }

    public string InnerRml
    {
        get => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.rml_element_get_inner_rml(Handle));
        set => NativeMethods.rml_element_set_inner_rml(Handle, value ?? string.Empty);
    }

    public int NumAttributes => NativeMethods.rml_element_get_num_attributes(Handle);
    public float ZIndex => NativeMethods.rml_element_get_z_index(Handle);

    public float AbsoluteLeft => NativeMethods.rml_element_get_absolute_left(Handle);
    public float AbsoluteTop => NativeMethods.rml_element_get_absolute_top(Handle);
    public float ClientLeft => NativeMethods.rml_element_get_client_left(Handle);
    public float ClientTop => NativeMethods.rml_element_get_client_top(Handle);
    public float ClientWidth => NativeMethods.rml_element_get_client_width(Handle);
    public float ClientHeight => NativeMethods.rml_element_get_client_height(Handle);
    public float OffsetLeft => NativeMethods.rml_element_get_offset_left(Handle);
    public float OffsetTop => NativeMethods.rml_element_get_offset_top(Handle);
    public float OffsetWidth => NativeMethods.rml_element_get_offset_width(Handle);
    public float OffsetHeight => NativeMethods.rml_element_get_offset_height(Handle);

    public float ScrollLeft
    {
        get => NativeMethods.rml_element_get_scroll_left(Handle);
        set => NativeMethods.rml_element_set_scroll_left(Handle, value);
    }

    public float ScrollTop
    {
        get => NativeMethods.rml_element_get_scroll_top(Handle);
        set => NativeMethods.rml_element_set_scroll_top(Handle, value);
    }

    public float ScrollWidth => NativeMethods.rml_element_get_scroll_width(Handle);
    public float ScrollHeight => NativeMethods.rml_element_get_scroll_height(Handle);

    public ElementDocument? OwnerDocument => WrapDocument(NativeMethods.rml_element_get_owner_document(Handle));
    public Context? Context => WrapContext(NativeMethods.rml_element_get_context(Handle));
    public Element? ParentNode => WrapElement(NativeMethods.rml_element_get_parent_node(Handle));
    public Element? NextSibling => WrapElement(NativeMethods.rml_element_get_next_sibling(Handle));
    public Element? PreviousSibling => WrapElement(NativeMethods.rml_element_get_previous_sibling(Handle));
    public Element? FirstChild => WrapElement(NativeMethods.rml_element_get_first_child(Handle));
    public Element? LastChild => WrapElement(NativeMethods.rml_element_get_last_child(Handle));
    public bool HasChildNodes => NativeMethods.rml_element_has_child_nodes(Handle);

    public string GetAddress(bool includePseudoClasses = false, bool includeParents = true) =>
        NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.rml_element_get_address(Handle, includePseudoClasses, includeParents));

    public void SetClass(string className, bool activate)
    {
        ArgumentNullException.ThrowIfNull(className);
        NativeMethods.rml_element_set_class(Handle, className, activate);
    }

    public bool IsClassSet(string className)
    {
        ArgumentNullException.ThrowIfNull(className);
        return NativeMethods.rml_element_is_class_set(Handle, className);
    }

    public void SetPseudoClass(string pseudoClass, bool activate)
    {
        ArgumentNullException.ThrowIfNull(pseudoClass);
        NativeMethods.rml_element_set_pseudo_class(Handle, pseudoClass, activate);
    }

    public bool IsPseudoClassSet(string pseudoClass)
    {
        ArgumentNullException.ThrowIfNull(pseudoClass);
        return NativeMethods.rml_element_is_pseudo_class_set(Handle, pseudoClass);
    }

    public bool SetProperty(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        return NativeMethods.rml_element_set_property(Handle, name, value);
    }

    public void RemoveProperty(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_remove_property(Handle, name);
    }

    public string? GetProperty(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.ReadOwnedUtf8(NativeMethods.rml_element_get_property_string(Handle, name));
    }

    public void SetAttribute(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_set_attribute_string(Handle, name, value ?? string.Empty);
    }

    public void SetAttribute(string name, int value)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_set_attribute_int(Handle, name, value);
    }

    public void SetAttribute(string name, float value)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_set_attribute_float(Handle, name, value);
    }

    public void SetAttribute(string name, bool value)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_set_attribute_bool(Handle, name, value);
    }

    public string GetAttribute(string name, string defaultValue = "")
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.ReadOwnedUtf8(NativeMethods.rml_element_get_attribute_string(Handle, name, defaultValue)) ?? defaultValue;
    }

    public int GetAttribute(string name, int defaultValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.rml_element_get_attribute_int(Handle, name, defaultValue);
    }

    public float GetAttribute(string name, float defaultValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.rml_element_get_attribute_float(Handle, name, defaultValue);
    }

    public bool GetAttribute(string name, bool defaultValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.rml_element_get_attribute_bool(Handle, name, defaultValue);
    }

    public bool HasAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.rml_element_has_attribute(Handle, name);
    }

    public void RemoveAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        NativeMethods.rml_element_remove_attribute(Handle, name);
    }

    public bool IsVisible(bool includeAncestors = false) =>
        NativeMethods.rml_element_is_visible(Handle, includeAncestors);

    public Vector2 GetAbsoluteOffset(BoxArea area = BoxArea.Content) =>
        NativeMethods.rml_element_get_absolute_offset(Handle, (int)area);

    public Vector2 GetRelativeOffset(BoxArea area = BoxArea.Content) =>
        NativeMethods.rml_element_get_relative_offset(Handle, (int)area);

    public void ScrollIntoView(bool alignWithTop = true) =>
        NativeMethods.rml_element_scroll_into_view(Handle, alignWithTop);

    public void ScrollIntoView(ScrollIntoViewOptions options) =>
        NativeMethods.rml_element_scroll_into_view_options(Handle, options);

    public void ScrollTo(Vector2 offset, ScrollBehavior behavior = ScrollBehavior.Instant) =>
        NativeMethods.rml_element_scroll_to(Handle, offset, (int)behavior);

    public bool IsPointWithinElement(Vector2 point) =>
        NativeMethods.rml_element_is_point_within_element(Handle, point);

    public bool Focus(bool focusVisible = false) =>
        NativeMethods.rml_element_focus(Handle, focusVisible);

    public void Blur() => NativeMethods.rml_element_blur(Handle);

    public void Click() => NativeMethods.rml_element_click(Handle);

    public void AddEventListener(string eventName, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(eventName);
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_element_add_event_listener(Handle, eventName, listener.Handle, inCapturePhase);
    }

    public void RemoveEventListener(string eventName, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(eventName);
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_element_remove_event_listener(Handle, eventName, listener.Handle, inCapturePhase);
    }

    public void AddEventListener(EventId eventId, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_element_add_event_listener_by_id(Handle, (ushort)eventId, listener.Handle, inCapturePhase);
    }

    public void RemoveEventListener(EventId eventId, EventListener listener, bool inCapturePhase = false)
    {
        ArgumentNullException.ThrowIfNull(listener);
        NativeMethods.rml_element_remove_event_listener_by_id(Handle, (ushort)eventId, listener.Handle, inCapturePhase);
    }

    public Element? Closest(string selectors)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        return WrapElement(NativeMethods.rml_element_closest(Handle, selectors));
    }

    public Element? GetChild(int index) =>
        WrapElement(NativeMethods.rml_element_get_child(Handle, index));

    public int GetNumChildren(bool includeNonDomElements = false) =>
        NativeMethods.rml_element_get_num_children(Handle, includeNonDomElements);

    public bool Contains(Element other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return NativeMethods.rml_element_contains(Handle, other.Handle);
    }

    public bool Matches(string selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return NativeMethods.rml_element_matches(Handle, selector);
    }

    public Element? GetElementById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return WrapElement(NativeMethods.rml_element_get_element_by_id(Handle, id));
    }

    public Element? QuerySelector(string selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return WrapElement(NativeMethods.rml_element_query_selector(Handle, selector));
    }

    public Element[] GetElementsByTagName(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        nint ptr = NativeMethods.rml_element_get_elements_by_tag_name(Handle, tag, out int count);
        return NativeMethods.ReadAndFreeElementList(ptr, count);
    }

    public Element[] GetElementsByClassName(string className)
    {
        ArgumentNullException.ThrowIfNull(className);
        nint ptr = NativeMethods.rml_element_get_elements_by_class_name(Handle, className, out int count);
        return NativeMethods.ReadAndFreeElementList(ptr, count);
    }

    public Element[] QuerySelectorAll(string selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        nint ptr = NativeMethods.rml_element_query_selector_all(Handle, selector, out int count);
        return NativeMethods.ReadAndFreeElementList(ptr, count);
    }

    public Element? AppendChild(OwnedElement child, bool domElement = true)
    {
        ArgumentNullException.ThrowIfNull(child);
        nint ownedHandle = child.TakeOwnership();
        return WrapElement(NativeMethods.rml_element_append_child(Handle, ownedHandle, domElement));
    }

    public Element? InsertBefore(OwnedElement child, Element adjacentElement)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(adjacentElement);
        nint ownedHandle = child.TakeOwnership();
        return WrapElement(NativeMethods.rml_element_insert_before(Handle, ownedHandle, adjacentElement.Handle));
    }

    public OwnedElement? RemoveChild(Element child)
    {
        ArgumentNullException.ThrowIfNull(child);
        nint ownedHandle = NativeMethods.rml_element_remove_child(Handle, child.Handle);
        return ownedHandle == 0 ? null : new OwnedElement(ownedHandle);
    }

    public bool Equals(Element? other) => other is not null && Handle == other.Handle;
    public override bool Equals(object? obj) => Equals(obj as Element);
    public override int GetHashCode() => Handle.GetHashCode();

    public static bool operator ==(Element? left, Element? right) => Equals(left, right);
    public static bool operator !=(Element? left, Element? right) => !Equals(left, right);

    private static Element? WrapElement(nint handle) => handle == 0 ? null : new Element(handle);
    private static ElementDocument? WrapDocument(nint handle) => handle == 0 ? null : new ElementDocument(handle);
    private static Context? WrapContext(nint handle) => handle == 0 ? null : new Context(handle);
}

public sealed class OwnedElement : IDisposable
{
    private nint _ownedHandle;
    private Element? _element;

    internal OwnedElement(nint ownedHandle)
    {
        _ownedHandle = ownedHandle;
    }

    public Element Element
    {
        get
        {
            ObjectDisposedException.ThrowIf(_ownedHandle == 0, this);
            return _element ??= new Element(NativeMethods.rml_owned_element_get(_ownedHandle));
        }
    }

    internal nint TakeOwnership()
    {
        ObjectDisposedException.ThrowIf(_ownedHandle == 0, this);
        nint handle = _ownedHandle;
        _ownedHandle = 0;
        _element = null;
        return handle;
    }

    public void Dispose()
    {
        if (_ownedHandle != 0)
        {
            NativeMethods.rml_owned_element_destroy(_ownedHandle);
            _ownedHandle = 0;
            _element = null;
        }
        GC.SuppressFinalize(this);
    }

    ~OwnedElement()
    {
        if (_ownedHandle != 0)
        {
            NativeMethods.rml_owned_element_destroy(_ownedHandle);
            _ownedHandle = 0;
        }
    }
}
