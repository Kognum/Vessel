using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public static class Rml
{
    public static bool Initialise() => NativeMethods.rml_initialise();

    public static void Shutdown() => NativeMethods.rml_shutdown();

    public static string GetVersion() => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.rml_get_version());

    public static void SetSystemInterface(SystemInterface? systemInterface) =>
        NativeMethods.rml_set_system_interface(systemInterface?.Handle ?? 0);

    public static void SetRenderInterface(RenderInterface? renderInterface) =>
        NativeMethods.rml_set_render_interface(renderInterface?.Handle ?? 0);

    public static void SetFileInterface(FileInterface? fileInterface) =>
        NativeMethods.rml_set_file_interface(fileInterface?.Handle ?? 0);

    public static Context? CreateContext(string name, Vector2i dimensions, RenderInterface? renderInterface = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        nint handle = NativeMethods.rml_create_context(name, dimensions, renderInterface?.Handle ?? 0);
        return handle == 0 ? null : new Context(handle);
    }

    public static bool RemoveContext(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NativeMethods.rml_remove_context(name);
    }

    public static Context? GetContext(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        nint handle = NativeMethods.rml_get_context_by_name(name);
        return handle == 0 ? null : new Context(handle);
    }

    public static Context? GetContext(int index)
    {
        nint handle = NativeMethods.rml_get_context_by_index(index);
        return handle == 0 ? null : new Context(handle);
    }

    public static int GetNumContexts() => NativeMethods.rml_get_num_contexts();

    public static bool LoadFontFace(
        string filePath,
        bool fallbackFace = false,
        FontWeight weight = FontWeight.Auto,
        int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        return NativeMethods.rml_load_font_face(filePath, fallbackFace, (ushort)weight, faceIndex);
    }

    public static bool LoadFontFace(
        string filePath,
        string family,
        FontStyle style,
        FontWeight weight = FontWeight.Auto,
        bool fallbackFace = false,
        int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        ArgumentNullException.ThrowIfNull(family);
        return NativeMethods.rml_load_font_face_with_style(filePath, family, (byte)style, (ushort)weight, fallbackFace, faceIndex);
    }

    public static unsafe bool LoadFontFace(
        ReadOnlySpan<byte> data,
        string family,
        FontStyle style,
        FontWeight weight = FontWeight.Auto,
        bool fallbackFace = false,
        int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(family);
        fixed (byte* pData = data)
        {
            return NativeMethods.rml_load_font_face_from_memory(
                pData,
                (nuint)data.Length,
                family,
                (byte)style,
                (ushort)weight,
                fallbackFace,
                faceIndex);
        }
    }

    public static void ReleaseTextures(RenderInterface? renderInterface = null) =>
        NativeMethods.rml_release_textures(renderInterface?.Handle ?? 0);

    public static bool ReleaseTexture(string source, RenderInterface? renderInterface = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        return NativeMethods.rml_release_texture(source, renderInterface?.Handle ?? 0);
    }

    public static void ReleaseCompiledGeometry(RenderInterface? renderInterface = null) =>
        NativeMethods.rml_release_compiled_geometry(renderInterface?.Handle ?? 0);

    public static void ReleaseFontResources() => NativeMethods.rml_release_font_resources();

    public static void ReleaseRenderManagers() => NativeMethods.rml_release_render_managers();
}
