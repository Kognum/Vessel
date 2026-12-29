using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vessel.Effekseer.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct EfkVector3f
{
    public float X;
    public float Y;
    public float Z;

    public static implicit operator Vector3(EfkVector3f v) => new(v.X, v.Y, v.Z);
    public static implicit operator EfkVector3f(Vector3 v) => new() { X = v.X, Y = v.Y, Z = v.Z };
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkVector4f
{
    public float X;
    public float Y;
    public float Z;
    public float W;

    public static implicit operator Vector4(EfkVector4f v) => new(v.X, v.Y, v.Z, v.W);
    public static implicit operator EfkVector4f(Vector4 v) => new() { X = v.X, Y = v.Y, Z = v.Z, W = v.W };
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkMatrix44
{
    public fixed float Values[16];

    public static implicit operator Matrix4x4(EfkMatrix44 m) => *(Matrix4x4*)&m;
    public static implicit operator EfkMatrix44(Matrix4x4 m) => *(EfkMatrix44*)&m;
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkLayerParameter
{
    public EfkVector3f ViewerPosition;
    public float DistanceBias;

    public static implicit operator LayerParameter(EfkLayerParameter p) => new()
    {
        ViewerPosition = p.ViewerPosition,
        DistanceBias = p.DistanceBias,
    };

    public static implicit operator EfkLayerParameter(LayerParameter p) => new()
    {
        ViewerPosition = p.ViewerPosition,
        DistanceBias = p.DistanceBias,
    };
}

internal static unsafe partial class NativeMethods
{
    private const string LibName = "effekseer_c";

    internal static string? ReadBorrowedUtf8(nint ptr) =>
        ptr == 0 ? null : Marshal.PtrToStringUTF8(ptr);

    internal static string ReadBorrowedUtf8OrEmpty(nint ptr) =>
        ptr == 0 ? string.Empty : Marshal.PtrToStringUTF8(ptr) ?? string.Empty;

    internal static string? ReadOwnedUtf8(nint ptr)
    {
        if (ptr == 0)
            return null;
        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            efk_free_string(ptr);
        }
    }

    internal static string ReadOwnedUtf8OrEmpty(nint ptr) =>
        ReadOwnedUtf8(ptr) ?? string.Empty;

    internal static void InvokeBytesCallback(
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> callback,
        nint ctx,
        ReadOnlySpan<byte> data)
    {
        if (callback == null)
            return;
        if (data.IsEmpty)
        {
            callback(ctx, null, 0);
            return;
        }
        fixed (byte* p = data)
        {
            callback(ctx, p, (nuint)data.Length);
        }
    }

    /* Memory & Logging */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_free_string(nint str);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_get_model_instance_count();

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_set_logger(delegate* unmanaged[Cdecl]<nint, int, byte*, void> callback, nint userData);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_clear_logger();

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_log(int logType, string message);

    /* Setting */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_setting_create();

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_release(nint setting);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_setting_get_coordinate_system(nint setting);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_coordinate_system(nint setting, int coordinateSystem);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_is_file_cache_enabled(nint setting, [MarshalAs(UnmanagedType.U1)] bool enabled);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_effect_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_texture_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_model_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_material_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_sound_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_curve_loader(nint setting, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_setting_set_vector_field_loader(nint setting, nint loader);

    /* Manager */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_manager_create(int instanceMax, [MarshalAs(UnmanagedType.U1)] bool autoFlip);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_release(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_launch_worker_threads(nint manager, uint threadCount);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_coordinate_system(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_coordinate_system(nint manager, int coordinateSystem);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_coordinate_system_mode(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_coordinate_system_mode(nint manager, int mode);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkMatrix44 efk_manager_get_coordinate_system_transform(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_set_coordinate_system_transform(nint manager, Matrix4x4* toExternal);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_manager_get_setting(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_setting(nint manager, nint setting);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_effect_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_texture_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_model_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_material_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_curve_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_sound_loader(nint manager, nint loader);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_sound_player(nint manager, nint player);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_collision_callback(
        nint manager,
        delegate* unmanaged[Cdecl]<nint, Vector3, Vector3, Vector3*, Vector3*, byte> callback,
        nint userData);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_removing_callback(
        nint manager,
        int handle,
        delegate* unmanaged[Cdecl]<nint, int, byte, void> callback,
        nint userData);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_play(nint manager, nint effect, EfkVector3f position, int startFrame);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_play_ex(nint manager, EfkPlayParameter* parameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_stop_effect(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_stop_all_effects(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_stop_root(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_stop_root_effect(nint manager, nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_exists(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_manager_get_effect(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_instance_count(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_total_instance_count(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_rest_instances_count(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_current_lod(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkLayerParameter efk_manager_get_layer_parameter(nint manager, int layer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_layer_parameter(nint manager, int layer, LayerParameter* param);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial Matrix43 efk_manager_get_matrix(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_matrix(nint manager, int handle, Matrix43* mat);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial Matrix43 efk_manager_get_base_matrix(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_base_matrix(nint manager, int handle, Matrix43* mat);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_manager_get_location(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_location(nint manager, int handle, EfkVector3f location);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_add_location(nint manager, int handle, EfkVector3f location);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_rotation(nint manager, int handle, float x, float y, float z);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_rotation_axis(nint manager, int handle, EfkVector3f axis, float angle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_scale(nint manager, int handle, float x, float y, float z);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkEffectFlipParameter efk_manager_get_effect_flip(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_effect_flip(nint manager, int handle, EfkEffectFlipParameter flip);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_all_color(nint manager, int handle, Color color);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_target_location(nint manager, int handle, EfkVector3f location);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial float efk_manager_get_dynamic_input(nint manager, int handle, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_dynamic_input(nint manager, int handle, int index, float value);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_send_trigger(nint manager, int handle, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_get_shown(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_shown(nint manager, int handle, [MarshalAs(UnmanagedType.U1)] bool shown);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_get_paused(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_paused(nint manager, int handle, [MarshalAs(UnmanagedType.U1)] bool paused);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_paused_to_all_effects(nint manager, [MarshalAs(UnmanagedType.U1)] bool paused);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_get_spawn_disabled(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_spawn_disabled(nint manager, int handle, [MarshalAs(UnmanagedType.U1)] bool spawnDisabled);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_layer(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_layer(nint manager, int handle, int layer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial long efk_manager_get_group_mask(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_group_mask(nint manager, int handle, long groupMask);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial float efk_manager_get_speed(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_speed(nint manager, int handle, float speed);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_time_scale_by_group(nint manager, long groupMask, float timeScale);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_time_scale_by_handle(nint manager, int handle, float timeScale);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_auto_drawing(nint manager, int handle, [MarshalAs(UnmanagedType.U1)] bool autoDraw);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_manager_get_user_data(nint manager, int handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_user_data(nint manager, int handle, nint userData);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_set_random_seed(nint manager, int handle, int seed);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_flip(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_update(nint manager, float deltaFrame);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_update_ex(nint manager, EfkUpdateParameter* parameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_begin_update(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_end_update(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_update_handle(nint manager, int handle, float deltaFrame);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_update_handle_to_move_to_frame(nint manager, int handle, float frame);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw(nint manager, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw_back(nint manager, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw_front(nint manager, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw_handle(nint manager, int handle, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw_handle_back(nint manager, int handle, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_draw_handle_front(nint manager, int handle, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_manager_get_is_culled(nint manager, int handle, EfkDrawParameter* drawParameter);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_camera_culling_mask_to_show_all_effects(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_update_time(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_manager_get_draw_time(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial DrawTime efk_manager_get_draw_time_breakdown(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_lock_rendering(nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_manager_unlock_rendering(nint manager);

    /* Effect */
    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_create_from_memory(nint manager, void* data, int size, float magnification, string? materialPath);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_create_from_path(nint manager, string path, float magnification, string? materialPath);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_create_from_memory_with_setting(nint setting, void* data, int size, float magnification, string? materialPath);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_create_from_path_with_setting(nint setting, string path, float magnification, string? materialPath);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_release(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_name(nint effect);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_name(nint effect, string name);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial float efk_effect_get_magnification(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_version(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_color_image_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_color_image_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_color_image(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_normal_image_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_normal_image_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_normal_image(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_distortion_image_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_distortion_image_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_distortion_image(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_wave_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_wave_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_wave(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_model_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_model_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_model(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_material_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_material_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_material(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_curve_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_curve_path(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_curve(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_get_procedural_model_count(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_procedural_model(nint effect, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_texture(nint effect, int index, int textureType, nint texture);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_sound(nint effect, int index, nint sound);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_model(nint effect, int index, nint model);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_material(nint effect, int index, nint material);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_curve(nint effect, int index, nint curve);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_set_procedural_model(nint effect, int index, nint model);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_effect_reload_from_memory(nint effect, nint* managers, int managersCount, void* data, int size, string? materialPath, int reloadingThreadType);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_effect_reload_from_path(nint effect, nint* managers, int managersCount, string path, string? materialPath, int reloadingThreadType);

    [LibraryImport(LibName, StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_reload_resources(nint effect, void* data, int size, string? materialPath);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_unload_resources(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EffectTerm efk_effect_calculate_term(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector4f efk_effect_get_default_dynamic_inputs(nint effect);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_get_root(nint effect);

    /* EffectNode */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_node_get_type(nint node);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_node_get_generation(nint node);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_effect_node_get_children_count(nint node);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_node_get_child(nint node, int index);

    /* Renderer */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_renderer_create(int squareMaxCount, EfkRendererCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_detach_and_release(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_attach_to_manager(nint renderer, nint manager);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_renderer_create_texture_loader(nint renderer, nint fileInterface, int colorSpaceType);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_renderer_create_model_loader(nint renderer, nint fileInterface);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_renderer_begin_rendering(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_renderer_end_rendering(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_reset_render_state(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_renderer_get_light_direction(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_light_direction(nint renderer, EfkVector3f direction);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial Color efk_renderer_get_light_color(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_light_color(nint renderer, Color color);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial Color efk_renderer_get_light_ambient_color(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_light_ambient_color(nint renderer, Color color);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_square_max_count(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkMatrix44 efk_renderer_get_projection_matrix(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_projection_matrix(nint renderer, Matrix4x4* mat);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkMatrix44 efk_renderer_get_camera_matrix(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_camera_matrix(nint renderer, Matrix4x4* mat);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkMatrix44 efk_renderer_get_camera_projection_matrix(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_renderer_get_camera_front_direction(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_renderer_get_camera_position(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_camera_parameter(nint renderer, EfkVector3f front, EfkVector3f position);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_draw_call_count(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_draw_vertex_count(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_reset_draw_call_count(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_reset_draw_vertex_count(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_render_mode(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_render_mode(nint renderer, int renderMode);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_texture_uv_style(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_texture_uv_style(nint renderer, int style);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_renderer_get_background_texture_uv_style(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_background_texture_uv_style(nint renderer, int style);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial float efk_renderer_get_time(nint renderer);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_time(nint renderer, float time);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_background(nint renderer, nuint textureUserHandle, int width, int height, int format);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_depth(nint renderer, nuint textureUserHandle, int width, int height, int format, DepthReconstructionParameter* reconstructionParam);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_maintain_gamma_color_in_linear_color_space(nint renderer, [MarshalAs(UnmanagedType.U1)] bool value);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_soft_particle_enabled(nint renderer, [MarshalAs(UnmanagedType.U1)] bool enabled);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_renderer_set_premultiplied_alpha_enabled(nint renderer, [MarshalAs(UnmanagedType.U1)] bool enabled);

    /* Resources */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_texture_create(nuint userHandle, int width, int height, int format);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nuint efk_texture_get_user_handle(nint texture);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_texture_get_width(nint texture);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_texture_get_height(nint texture);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_texture_release(nint texture);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_model_create_from_memory(void* data, int size);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_model_create_from_vertices(ModelVertex* vertices, int vertexCount, ModelFace* faces, int faceCount);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_model_get_frame_count(nint model);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_model_get_vertex_count(nint model, int frameIndex);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_model_get_face_count(nint model, int frameIndex);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_model_get_is_valid(nint model);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_model_store_buffer_to_gpu(nint model, nint renderer, [MarshalAs(UnmanagedType.U1)] bool flipVertexColor);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_model_release(nint model);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_create(EfkMaterialCreateInfo* info);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nuint efk_material_get_user_handle(nint material);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_material_release(nint material);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_file_create();

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_material_file_destroy(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_material_file_load(nint materialFile, byte* data, int size);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial ulong efk_material_file_get_guid(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_shading_model(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_material_file_get_is_simple_vertex(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_material_file_get_has_refraction(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_file_get_generic_code(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_texture_count(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_file_get_texture_name(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_texture_wrap(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_texture_color_type(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_texture_index(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_uniform_count(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_file_get_uniform_name(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_uniform_index(nint materialFile, int index);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_custom_data1_count(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int efk_material_file_get_custom_data2_count(nint materialFile);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_curve_create_from_memory(void* data, int size);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static partial bool efk_curve_get_is_valid(nint curve);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial float efk_curve_get_length(nint curve);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_curve_calculate_point(nint curve, float t, float magnification);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_curve_release(nint curve);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_vector_field_create(int sizeX, int sizeY, int sizeZ, int stride);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_vector_field_get_size(nint vectorField, int* outX, int* outY, int* outZ);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial EfkVector3f efk_vector_field_get_data(nint vectorField, EfkVector3f position, int samplingMode);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_vector_field_release(nint vectorField);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_sound_data_create(nuint userHandle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nuint efk_sound_data_get_user_handle(nint soundData);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_sound_data_release(nint soundData);

    /* Default loader factories */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_create_default_effect_loader(nint fileInterface);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_create_default_curve_loader(nint fileInterface);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_create_default_vector_field_loader(nint fileInterface);

    /* Bridge lifecycle */
    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_file_interface_create(EfkFileInterfaceCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_file_interface_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_effect_loader_create(EfkEffectLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_effect_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_texture_loader_create(EfkTextureLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_texture_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_model_loader_create(EfkModelLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_model_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_material_loader_create(EfkMaterialLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_material_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_curve_loader_create(EfkCurveLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_curve_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_vector_field_loader_create(EfkVectorFieldLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_vector_field_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_sound_loader_create(EfkSoundLoaderCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_sound_loader_release(nint handle);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial nint efk_sound_player_create(EfkSoundPlayerCallbacks* callbacks);

    [LibraryImport(LibName)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void efk_sound_player_release(nint handle);
}
