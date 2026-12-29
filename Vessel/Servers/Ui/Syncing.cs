using System.Text.RegularExpressions;
using Vessel.Components;
using Vessel.Core;
using Vessel.RmlUi;

namespace Vessel.Servers;

public static partial class UiServer
{
    private static readonly Regex BindingPattern = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

    private static readonly (string Name, EventId Id, UiEventType Type)[] SubscribedEvents =
    [
        ("click", EventId.Click, UiEventType.Click),
        ("dblclick", EventId.Dblclick, UiEventType.DoubleClick),
        ("mousedown", EventId.Mousedown, UiEventType.MouseDown),
        ("mouseup", EventId.Mouseup, UiEventType.MouseUp),
        ("mouseover", EventId.Mouseover, UiEventType.MouseOver),
        ("mouseout", EventId.Mouseout, UiEventType.MouseOut),
        ("focus", EventId.Focus, UiEventType.Focus),
        ("blur", EventId.Blur, UiEventType.Blur),
        ("change", EventId.Change, UiEventType.Change),
        ("submit", EventId.Submit, UiEventType.Submit),
        ("keydown", EventId.Keydown, UiEventType.KeyDown),
        ("keyup", EventId.Keyup, UiEventType.KeyUp),
        ("scroll", EventId.Scroll, UiEventType.Scroll),
    ];

    private sealed class TemplateBinding
    {
        public readonly Element Element;
        public readonly string Template;
        public string LastRendered;

        public TemplateBinding(Element element, string template)
        {
            Element = element;
            Template = template;
            LastRendered = template;
        }
    }

    private sealed class PageEventListener : EventListener
    {
        private readonly Entity _entity;
        private readonly ElementDocument _document;

        public PageEventListener(Entity entity, ElementDocument document)
        {
            _entity = entity;
            _document = document;
        }

        public override void ProcessEvent(Event e)
        {
            if (!TryMapEventType(e.Id, out UiEventType eventType))
                return;

            var world = Game.CurrentWorld;
            if (!world.IsAlive(_entity) || !world.HasComponent<UiPageComponent>(_entity))
                return;

            ref UiPageComponent page = ref world.GetComponent<UiPageComponent>(_entity);
            if (!ShouldProcess(page.ProcessMode, world.IsPaused) || page.Events is null || page.Events.Count == 0)
                return;

            Element? current = e.TargetElement;
            while (current is not null)
            {
                string id = current.Id;
                if (!string.IsNullOrEmpty(id) && page.Events.TryGetValue(id, out var handler) && handler is not null)
                {
                    handler(world, _entity, eventType);
                    return;
                }

                if (current.Equals(_document))
                    break;

                current = current.ParentNode;
            }
        }
    }

    private sealed class PageRuntime
    {
        public int Id;
        public Entity Entity;
        public ElementDocument? Document;
        public PageEventListener? Listener;
        public string LastDocument = string.Empty;
        public string LastStyle = string.Empty;
        public bool LastVisible = true;
        public int LastLayer;
        public readonly List<TemplateBinding> TemplateBindings = new();
    }

    private static readonly Dictionary<int, PageRuntime> _runtimes = new();
    private static readonly HashSet<int> _seenRuntimeIds = new();
    private static readonly List<int> _staleRuntimeIds = new();
    private static readonly List<PageRuntime> _layerSortList = new();
    private static int _nextRuntimeId = 1;
    private static bool _hasVisiblePages;

    private static bool HasVisiblePages => _hasVisiblePages;

    internal static void Update(double deltaTime)
    {
        if (!_initialised || _context is null)
            return;

        var world = Game.CurrentWorld;
        var pool = world.GetPool<UiPageComponent>();

        _seenRuntimeIds.Clear();
        bool layerOrderDirty = false;
        bool anyVisible = false;

        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref UiPageComponent page = ref pool.Dense[i];

            if (page.RuntimeId == 0 || !_runtimes.TryGetValue(page.RuntimeId, out PageRuntime? runtime))
            {
                int id = _nextRuntimeId++;
                page.RuntimeId = id;
                runtime = new PageRuntime { Id = id, Entity = entity };
                _runtimes[id] = runtime;
                layerOrderDirty = true;
            }

            runtime.Entity = entity;
            _seenRuntimeIds.Add(runtime.Id);

            string docSource = page.Document ?? string.Empty;
            string styleSource = page.Style ?? string.Empty;

            if (runtime.Document is null ||
                !string.Equals(runtime.LastDocument, docSource, StringComparison.Ordinal) ||
                !string.Equals(runtime.LastStyle, styleSource, StringComparison.Ordinal))
            {
                ReloadRuntimeDocument(runtime, docSource, styleSource, page.Visible, page.Layer);
                layerOrderDirty = true;
            }

            if (runtime.Document is not null)
            {
                if (runtime.LastVisible != page.Visible)
                {
                    runtime.LastVisible = page.Visible;
                    if (page.Visible)
                        runtime.Document.Show(ModalFlag.None, FocusFlag.Auto, ScrollFlag.Auto);
                    else
                        runtime.Document.Hide();
                    layerOrderDirty = true;
                }

                if (runtime.LastLayer != page.Layer)
                {
                    runtime.LastLayer = page.Layer;
                    layerOrderDirty = true;
                }

                if (page.Visible)
                    anyVisible = true;

                if (ShouldProcess(page.ProcessMode, world.IsPaused) && page.Bindings is not null)
                    UpdateBindings(runtime, page.Bindings);
            }
        }

        _staleRuntimeIds.Clear();
        foreach (int id in _runtimes.Keys)
        {
            if (!_seenRuntimeIds.Contains(id))
                _staleRuntimeIds.Add(id);
        }

        if (_staleRuntimeIds.Count > 0)
        {
            for (int i = 0; i < _staleRuntimeIds.Count; i++)
                DisposeRuntime(_staleRuntimeIds[i]);
            layerOrderDirty = true;
        }

        _hasVisiblePages = anyVisible;

        if (layerOrderDirty)
            ApplyLayerOrder();

        _context.Update();
    }

    private static void ReloadRuntimeDocument(PageRuntime runtime, string docSource, string styleSource, bool visible, int layer)
    {
        UnloadRuntimeDocument(runtime);

        runtime.LastDocument = docSource;
        runtime.LastStyle = styleSource;
        runtime.LastVisible = visible;
        runtime.LastLayer = layer;
        runtime.TemplateBindings.Clear();

        if (_context is null || string.IsNullOrWhiteSpace(docSource))
            return;

        string markup = BuildDocumentMarkup(docSource, styleSource);
        ElementDocument? document = _context.LoadDocumentFromMemory(markup, $"memory://page_{runtime.Id}");
        if (document is null)
            return;

        runtime.Document = document;

        var listener = new PageEventListener(runtime.Entity, document);
        runtime.Listener = listener;
        for (int i = 0; i < SubscribedEvents.Length; i++)
            document.AddEventListener(SubscribedEvents[i].Name, listener);

        CollectTemplateBindings(document, runtime.TemplateBindings);

        if (visible)
            document.Show(ModalFlag.None, FocusFlag.Auto, ScrollFlag.Auto);
        else
            document.Hide();
    }

    private static void UnloadRuntimeDocument(PageRuntime runtime)
    {
        if (runtime.Document is not null)
        {
            if (runtime.Listener is not null)
            {
                for (int i = 0; i < SubscribedEvents.Length; i++)
                    runtime.Document.RemoveEventListener(SubscribedEvents[i].Name, runtime.Listener);
            }

            _context?.UnloadDocument(runtime.Document);
            runtime.Document = null;
        }

        runtime.Listener?.Dispose();
        runtime.Listener = null;
        runtime.TemplateBindings.Clear();
    }

    private static void DisposeRuntime(int runtimeId)
    {
        if (!_runtimes.Remove(runtimeId, out PageRuntime? runtime))
            return;
        UnloadRuntimeDocument(runtime);
    }

    private static void DisposeAllRuntimes()
    {
        foreach (PageRuntime runtime in _runtimes.Values)
            UnloadRuntimeDocument(runtime);
        _runtimes.Clear();
        _hasVisiblePages = false;
    }

    private static void ApplyLayerOrder()
    {
        _layerSortList.Clear();
        foreach (PageRuntime runtime in _runtimes.Values)
        {
            if (runtime.Document is not null && runtime.LastVisible)
                _layerSortList.Add(runtime);
        }

        _layerSortList.Sort((a, b) =>
        {
            int cmp = a.LastLayer.CompareTo(b.LastLayer);
            return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
        });

        for (int i = 0; i < _layerSortList.Count; i++)
            _layerSortList[i].Document?.PullToFront();
    }

    private static void CollectTemplateBindings(Element element, List<TemplateBinding> output)
    {
        int childCount = element.GetNumChildren();
        bool hasElementChildren = false;

        for (int i = 0; i < childCount; i++)
        {
            Element? child = element.GetChild(i);
            if (child is null)
                continue;

            if (!string.Equals(child.TagName, "#text", StringComparison.Ordinal))
            {
                hasElementChildren = true;
                CollectTemplateBindings(child, output);
            }
        }

        if (!hasElementChildren && childCount > 0)
        {
            string innerRml = element.InnerRml;
            if (innerRml.Contains("{{", StringComparison.Ordinal) && innerRml.Contains("}}", StringComparison.Ordinal))
                output.Add(new TemplateBinding(element, innerRml));
        }
    }

    private static void UpdateBindings(PageRuntime runtime, Dictionary<string, string> bindings)
    {
        for (int i = 0; i < runtime.TemplateBindings.Count; i++)
        {
            TemplateBinding tb = runtime.TemplateBindings[i];
            string rendered = BindingPattern.Replace(tb.Template, match =>
            {
                string key = match.Groups[1].Value;
                return bindings.TryGetValue(key, out string? value) ? value : match.Value;
            });

            if (!string.Equals(rendered, tb.LastRendered, StringComparison.Ordinal))
            {
                tb.Element.InnerRml = rendered;
                tb.LastRendered = rendered;
            }
        }
    }

    internal static string BuildDocumentMarkup(string document, string style)
    {
        string defaultStyleTag = $"<style>body {{ font-family: {DefaultFontFamily}; }}</style>";
        string styleTag = string.IsNullOrWhiteSpace(style) ? string.Empty : $"<style>{style}</style>";

        if (!document.Contains("<rml", StringComparison.OrdinalIgnoreCase))
            return $"<rml><head>{defaultStyleTag}{styleTag}</head><body>{document}</body></rml>";

        int headOpenIndex = document.IndexOf("<head", StringComparison.OrdinalIgnoreCase);
        if (headOpenIndex >= 0)
        {
            int headOpenEnd = document.IndexOf('>', headOpenIndex);
            if (headOpenEnd >= 0)
                document = document.Insert(headOpenEnd + 1, defaultStyleTag);
        }
        else
        {
            int rmlOpenEnd = document.IndexOf('>', document.IndexOf("<rml", StringComparison.OrdinalIgnoreCase));
            if (rmlOpenEnd >= 0)
                document = document.Insert(rmlOpenEnd + 1, $"<head>{defaultStyleTag}{styleTag}</head>");
            return document;
        }

        if (!string.IsNullOrEmpty(styleTag))
        {
            int headCloseIndex = document.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            if (headCloseIndex >= 0)
                document = document.Insert(headCloseIndex, styleTag);
        }

        return document;
    }

    private static bool TryMapEventType(EventId id, out UiEventType type)
    {
        switch (id)
        {
            case EventId.Click: type = UiEventType.Click; return true;
            case EventId.Dblclick: type = UiEventType.DoubleClick; return true;
            case EventId.Mousedown: type = UiEventType.MouseDown; return true;
            case EventId.Mouseup: type = UiEventType.MouseUp; return true;
            case EventId.Mouseover: type = UiEventType.MouseOver; return true;
            case EventId.Mouseout: type = UiEventType.MouseOut; return true;
            case EventId.Focus: type = UiEventType.Focus; return true;
            case EventId.Blur: type = UiEventType.Blur; return true;
            case EventId.Change: type = UiEventType.Change; return true;
            case EventId.Submit: type = UiEventType.Submit; return true;
            case EventId.Keydown: type = UiEventType.KeyDown; return true;
            case EventId.Keyup: type = UiEventType.KeyUp; return true;
            case EventId.Scroll: type = UiEventType.Scroll; return true;
            default: type = default; return false;
        }
    }

    private static bool ShouldProcess(ProcessMode mode, bool isPaused) => mode switch
    {
        ProcessMode.Always => true,
        ProcessMode.WhenPaused => isPaused,
        ProcessMode.WhenPlaying => !isPaused,
        _ => false
    };
}
