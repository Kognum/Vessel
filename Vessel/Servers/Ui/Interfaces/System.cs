using System.Numerics;
using SDL3;
using Vessel.Helper;
using Vessel.RmlUi;

namespace Vessel.Servers.Ui;

internal sealed class VesselSystemInterface : SystemInterface
{
    private readonly IntPtr _window;
    private readonly Dictionary<SDL.SystemCursor, IntPtr> _cursors = new();
    private bool _disposed;

    public VesselSystemInterface(IntPtr window)
    {
        _window = window;
    }

    public override double GetElapsedTime() => SDL.GetTicks() / 1000.0;

    public override bool LogMessage(LogType type, string message)
    {
        switch (type)
        {
            case LogType.Error:
            case LogType.Assert:
                Log.Error($"RmlUi: {message}");
                break;
            case LogType.Warning:
                Log.Warning($"RmlUi: {message}");
                break;
            case LogType.Info:
            case LogType.Always:
                // Log.Info($"RmlUi: {message}"); // annoying
                break;
        }
        return true;
    }

    public override int TranslateString(string input, out string translated)
    {
        var translator = UiServer.Translator;
        if (translator is not null)
        {
            translated = translator(input);
            return string.Equals(translated, input, StringComparison.Ordinal) ? 0 : 1;
        }

        translated = input;
        return 0;
    }

    public override string JoinPath(string documentPath, string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        if (Path.IsPathRooted(path) || path.Contains("://", StringComparison.Ordinal))
            return path;

        if (string.IsNullOrEmpty(documentPath) ||
            documentPath.StartsWith("memory://", StringComparison.OrdinalIgnoreCase) ||
            documentPath.StartsWith("memory|", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        string doc = VesselFileInterface.StripScheme(documentPath).Replace('\\', '/');
        int lastSlash = doc.LastIndexOf('/');
        if (lastSlash < 0)
            return NormalizeRelativePath(path);

        string dir = doc[..lastSlash];
        return NormalizeRelativePath($"{dir}/{path}");
    }

    public override void SetMouseCursor(string cursorName)
    {
        SDL.SystemCursor id = cursorName switch
        {
            "pointer" => SDL.SystemCursor.Pointer,
            "text" => SDL.SystemCursor.Text,
            "move" => SDL.SystemCursor.Move,
            "crosshair" => SDL.SystemCursor.Crosshair,
            "not-allowed" => SDL.SystemCursor.NotAllowed,
            "ns-resize" => SDL.SystemCursor.NSResize,
            "ew-resize" => SDL.SystemCursor.EWResize,
            _ => SDL.SystemCursor.Default
        };

        if (!_cursors.TryGetValue(id, out IntPtr cursor))
        {
            cursor = SDL.CreateSystemCursor(id);
            if (cursor != IntPtr.Zero)
                _cursors[id] = cursor;
        }

        if (cursor != IntPtr.Zero)
            SDL.SetCursor(cursor);
    }

    public override void SetClipboardText(string text) => SDL.SetClipboardText(text);

    public override string GetClipboardText() => SDL.GetClipboardText() ?? string.Empty;

    public override void ActivateKeyboard(Vector2 caretPosition, float lineHeight)
    {
        if (_window != IntPtr.Zero)
            SDL.StartTextInput(_window);
    }

    public override void DeactivateKeyboard()
    {
        if (_window != IntPtr.Zero)
            SDL.StopTextInput(_window);
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            foreach (IntPtr cursor in _cursors.Values)
            {
                if (cursor != IntPtr.Zero)
                    SDL.DestroyCursor(cursor);
            }
            _cursors.Clear();
        }

        base.Dispose(disposing);
    }

    private static string NormalizeRelativePath(string path)
    {
        string[] parts = path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var stack = new List<string>(parts.Length);
        foreach (string part in parts)
        {
            if (part == ".")
                continue;
            if (part == ".." && stack.Count > 0 && stack[^1] != "..")
            {
                stack.RemoveAt(stack.Count - 1);
                continue;
            }
            stack.Add(part);
        }
        return string.Join('/', stack);
    }
}
