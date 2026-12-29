using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public sealed class ElementDocument : Element
{
    internal nint DocumentHandle { get; }

    internal ElementDocument(nint documentHandle)
        : base(NativeMethods.rml_document_as_element(documentHandle))
    {
        DocumentHandle = documentHandle;
    }

    public string Title
    {
        get => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_document_get_title(DocumentHandle));
        set => NativeMethods.rml_document_set_title(DocumentHandle, value ?? string.Empty);
    }

    public string SourceUrl => NativeMethods.ReadBorrowedUtf8OrEmpty(NativeMethods.rml_document_get_source_url(DocumentHandle));

    public bool IsModal => NativeMethods.rml_document_is_modal(DocumentHandle);

    public Context? GetContext()
    {
        nint handle = NativeMethods.rml_document_get_context(DocumentHandle);
        return handle == 0 ? null : new Context(handle);
    }

    public void ReloadStyleSheet() => NativeMethods.rml_document_reload_style_sheet(DocumentHandle);

    public void PullToFront() => NativeMethods.rml_document_pull_to_front(DocumentHandle);

    public void PushToBack() => NativeMethods.rml_document_push_to_back(DocumentHandle);

    public void Show(
        ModalFlag modalFlag = ModalFlag.None,
        FocusFlag focusFlag = FocusFlag.Auto,
        ScrollFlag scrollFlag = ScrollFlag.Auto) =>
        NativeMethods.rml_document_show(DocumentHandle, (int)modalFlag, (int)focusFlag, (int)scrollFlag);

    public void Hide() => NativeMethods.rml_document_hide(DocumentHandle);

    public void Close() => NativeMethods.rml_document_close(DocumentHandle);

    public void UpdateDocument() => NativeMethods.rml_document_update_document(DocumentHandle);

    public OwnedElement? CreateElement(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        nint ownedHandle = NativeMethods.rml_document_create_element(DocumentHandle, name);
        return ownedHandle == 0 ? null : new OwnedElement(ownedHandle);
    }

    public OwnedElement? CreateTextNode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        nint ownedHandle = NativeMethods.rml_document_create_text_node(DocumentHandle, text);
        return ownedHandle == 0 ? null : new OwnedElement(ownedHandle);
    }
}
