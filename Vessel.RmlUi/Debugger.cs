using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public static class Debugger
{
    public static bool Initialise(Context hostContext)
    {
        ArgumentNullException.ThrowIfNull(hostContext);
        return NativeMethods.rml_debugger_initialise(hostContext.Handle);
    }

    public static void Shutdown() => NativeMethods.rml_debugger_shutdown();

    public static bool SetContext(Context? context) =>
        NativeMethods.rml_debugger_set_context(context?.Handle ?? 0);

    public static void SetVisible(bool visibility) =>
        NativeMethods.rml_debugger_set_visible(visibility);

    public static bool IsVisible() => NativeMethods.rml_debugger_is_visible();
}
