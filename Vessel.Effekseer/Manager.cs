using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public delegate bool CollisionCallback(Vector3 start, Vector3 end, out Vector3 collisionPosition, out Vector3 collisionNormal);
public delegate void EffectRemovingCallback(int handle, bool isRemovingManager);

public sealed class Manager : IDisposable
{
    private nint _handle;
    private GCHandle _collisionHandle;
    private readonly Dictionary<int, GCHandle> _removingHandles = new();
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    private Manager(nint handle)
    {
        _handle = handle;
    }

    public static Manager? Create(int instanceMax, bool autoFlip = true)
    {
        nint h = NativeMethods.efk_manager_create(instanceMax, autoFlip);
        return h == 0 ? null : new Manager(h);
    }

    public void LaunchWorkerThreads(uint threadCount) =>
        NativeMethods.efk_manager_launch_worker_threads(Handle, threadCount);

    public CoordinateSystem CoordinateSystem
    {
        get => (CoordinateSystem)NativeMethods.efk_manager_get_coordinate_system(Handle);
        set => NativeMethods.efk_manager_set_coordinate_system(Handle, (int)value);
    }

    public CoordinateSystemMode CoordinateSystemMode
    {
        get => (CoordinateSystemMode)NativeMethods.efk_manager_get_coordinate_system_mode(Handle);
        set => NativeMethods.efk_manager_set_coordinate_system_mode(Handle, (int)value);
    }

    public Matrix4x4 GetCoordinateSystemTransform() =>
        NativeMethods.efk_manager_get_coordinate_system_transform(Handle);

    public unsafe bool SetCoordinateSystemTransform(Matrix4x4 toExternal) =>
        NativeMethods.efk_manager_set_coordinate_system_transform(Handle, &toExternal);

    public Setting? Setting
    {
        get
        {
            nint h = NativeMethods.efk_manager_get_setting(Handle);
            return h == 0 ? null : new Setting(h);
        }
        set => NativeMethods.efk_manager_set_setting(Handle, value?.Handle ?? 0);
    }

    public void SetEffectLoader(EffectLoader? loader) =>
        NativeMethods.efk_manager_set_effect_loader(Handle, loader?.Handle ?? 0);

    public void SetTextureLoader(TextureLoader? loader) =>
        NativeMethods.efk_manager_set_texture_loader(Handle, loader?.Handle ?? 0);

    public void SetModelLoader(ModelLoader? loader) =>
        NativeMethods.efk_manager_set_model_loader(Handle, loader?.Handle ?? 0);

    public void SetMaterialLoader(MaterialLoader? loader) =>
        NativeMethods.efk_manager_set_material_loader(Handle, loader?.Handle ?? 0);

    public void SetCurveLoader(CurveLoader? loader) =>
        NativeMethods.efk_manager_set_curve_loader(Handle, loader?.Handle ?? 0);

    public void SetSoundLoader(SoundLoader? loader) =>
        NativeMethods.efk_manager_set_sound_loader(Handle, loader?.Handle ?? 0);

    public void SetSoundPlayer(SoundPlayer? player) =>
        NativeMethods.efk_manager_set_sound_player(Handle, player?.Handle ?? 0);

    public unsafe void SetCollisionCallback(CollisionCallback? callback)
    {
        nint h = Handle;
        if (_collisionHandle.IsAllocated)
            _collisionHandle.Free();

        if (callback is null)
        {
            NativeMethods.efk_manager_set_collision_callback(h, null, 0);
            return;
        }

        _collisionHandle = GCHandle.Alloc(callback);
        NativeMethods.efk_manager_set_collision_callback(h, &OnCollision, GCHandle.ToIntPtr(_collisionHandle));
    }

    public unsafe void SetRemovingCallback(int handle, EffectRemovingCallback? callback)
    {
        nint h = Handle;
        if (_removingHandles.Remove(handle, out GCHandle old))
            old.Free();

        if (callback is null)
        {
            NativeMethods.efk_manager_set_removing_callback(h, handle, null, 0);
            return;
        }

        var gc = GCHandle.Alloc(callback);
        _removingHandles[handle] = gc;
        NativeMethods.efk_manager_set_removing_callback(h, handle, &OnRemoving, GCHandle.ToIntPtr(gc));
    }

    public int Play(Effect effect, Vector3 position, int startFrame = 0)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return NativeMethods.efk_manager_play(Handle, effect.Handle, position, startFrame);
    }

    public int Play(Effect effect, float x, float y, float z, int startFrame = 0) =>
        Play(effect, new Vector3(x, y, z), startFrame);

    public unsafe int Play(in PlayParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter.Effect);
        int extCount = parameter.ExternalModels?.Length ?? 0;
        if (extCount > 0)
        {
            var ext = stackalloc EfkExternalModel[extCount];
            for (int i = 0; i < extCount; i++)
            {
                ext[i] = new EfkExternalModel
                {
                    Model = parameter.ExternalModels![i].Model?.Handle ?? 0,
                    Transform = parameter.ExternalModels[i].Transform,
                };
            }
            var native = new EfkPlayParameter
            {
                Effect = parameter.Effect.Handle,
                Position = parameter.Position,
                Rotation = parameter.Rotation,
                Scale = parameter.Scale,
                StartFrame = parameter.StartFrame,
                ExternalModels = ext,
                ExternalModelCount = extCount,
                Flip = EfkEffectFlipParameter.From(parameter.Flip),
            };
            return NativeMethods.efk_manager_play_ex(Handle, &native);
        }
        else
        {
            var native = new EfkPlayParameter
            {
                Effect = parameter.Effect.Handle,
                Position = parameter.Position,
                Rotation = parameter.Rotation,
                Scale = parameter.Scale,
                StartFrame = parameter.StartFrame,
                ExternalModels = null,
                ExternalModelCount = 0,
                Flip = EfkEffectFlipParameter.From(parameter.Flip),
            };
            return NativeMethods.efk_manager_play_ex(Handle, &native);
        }
    }

    public void StopEffect(int handle) => NativeMethods.efk_manager_stop_effect(Handle, handle);
    public void StopAllEffects() => NativeMethods.efk_manager_stop_all_effects(Handle);
    public void StopRoot(int handle) => NativeMethods.efk_manager_stop_root(Handle, handle);

    public void StopRoot(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        NativeMethods.efk_manager_stop_root_effect(Handle, effect.Handle);
    }

    public bool Exists(int handle) => NativeMethods.efk_manager_exists(Handle, handle);

    public Effect? GetEffect(int handle)
    {
        nint h = NativeMethods.efk_manager_get_effect(Handle, handle);
        return h == 0 ? null : new Effect(h);
    }

    public int GetInstanceCount(int handle) => NativeMethods.efk_manager_get_instance_count(Handle, handle);
    public int TotalInstanceCount => NativeMethods.efk_manager_get_total_instance_count(Handle);
    public int RestInstancesCount => NativeMethods.efk_manager_get_rest_instances_count(Handle);
    public int GetCurrentLod(int handle) => NativeMethods.efk_manager_get_current_lod(Handle, handle);

    public LayerParameter GetLayerParameter(int layer) => NativeMethods.efk_manager_get_layer_parameter(Handle, layer);

    public unsafe void SetLayerParameter(int layer, LayerParameter parameter) =>
        NativeMethods.efk_manager_set_layer_parameter(Handle, layer, &parameter);

    public Matrix43 GetMatrix(int handle) => NativeMethods.efk_manager_get_matrix(Handle, handle);
    public unsafe void SetMatrix(int handle, Matrix43 matrix) => NativeMethods.efk_manager_set_matrix(Handle, handle, &matrix);
    public Matrix43 GetBaseMatrix(int handle) => NativeMethods.efk_manager_get_base_matrix(Handle, handle);
    public unsafe void SetBaseMatrix(int handle, Matrix43 matrix) => NativeMethods.efk_manager_set_base_matrix(Handle, handle, &matrix);

    public Vector3 GetLocation(int handle) => NativeMethods.efk_manager_get_location(Handle, handle);
    public void SetLocation(int handle, Vector3 location) => NativeMethods.efk_manager_set_location(Handle, handle, location);
    public void SetLocation(int handle, float x, float y, float z) => NativeMethods.efk_manager_set_location(Handle, handle, new Vector3(x, y, z));
    public void AddLocation(int handle, Vector3 location) => NativeMethods.efk_manager_add_location(Handle, handle, location);

    public void SetRotation(int handle, float x, float y, float z) => NativeMethods.efk_manager_set_rotation(Handle, handle, x, y, z);
    public void SetRotation(int handle, Vector3 axis, float angle) => NativeMethods.efk_manager_set_rotation_axis(Handle, handle, axis, angle);
    public void SetScale(int handle, float x, float y, float z) => NativeMethods.efk_manager_set_scale(Handle, handle, x, y, z);

    public EffectFlipParameter GetEffectFlip(int handle) =>
        NativeMethods.efk_manager_get_effect_flip(Handle, handle).ToPublic();

    public void SetEffectFlip(int handle, EffectFlipParameter flip) =>
        NativeMethods.efk_manager_set_effect_flip(Handle, handle, EfkEffectFlipParameter.From(flip));

    public void SetAllColor(int handle, Color color) => NativeMethods.efk_manager_set_all_color(Handle, handle, color);
    public void SetTargetLocation(int handle, Vector3 location) => NativeMethods.efk_manager_set_target_location(Handle, handle, location);
    public void SetTargetLocation(int handle, float x, float y, float z) => NativeMethods.efk_manager_set_target_location(Handle, handle, new Vector3(x, y, z));

    public float GetDynamicInput(int handle, int index) => NativeMethods.efk_manager_get_dynamic_input(Handle, handle, index);
    public void SetDynamicInput(int handle, int index, float value) => NativeMethods.efk_manager_set_dynamic_input(Handle, handle, index, value);
    public void SendTrigger(int handle, int index) => NativeMethods.efk_manager_send_trigger(Handle, handle, index);

    public bool GetShown(int handle) => NativeMethods.efk_manager_get_shown(Handle, handle);
    public void SetShown(int handle, bool shown) => NativeMethods.efk_manager_set_shown(Handle, handle, shown);
    public bool GetPaused(int handle) => NativeMethods.efk_manager_get_paused(Handle, handle);
    public void SetPaused(int handle, bool paused) => NativeMethods.efk_manager_set_paused(Handle, handle, paused);
    public void SetPausedToAllEffects(bool paused) => NativeMethods.efk_manager_set_paused_to_all_effects(Handle, paused);
    public bool GetSpawnDisabled(int handle) => NativeMethods.efk_manager_get_spawn_disabled(Handle, handle);
    public void SetSpawnDisabled(int handle, bool spawnDisabled) => NativeMethods.efk_manager_set_spawn_disabled(Handle, handle, spawnDisabled);

    public int GetLayer(int handle) => NativeMethods.efk_manager_get_layer(Handle, handle);
    public void SetLayer(int handle, int layer) => NativeMethods.efk_manager_set_layer(Handle, handle, layer);
    public long GetGroupMask(int handle) => NativeMethods.efk_manager_get_group_mask(Handle, handle);
    public void SetGroupMask(int handle, long groupMask) => NativeMethods.efk_manager_set_group_mask(Handle, handle, groupMask);
    public float GetSpeed(int handle) => NativeMethods.efk_manager_get_speed(Handle, handle);
    public void SetSpeed(int handle, float speed) => NativeMethods.efk_manager_set_speed(Handle, handle, speed);
    public void SetTimeScaleByGroup(long groupMask, float timeScale) => NativeMethods.efk_manager_set_time_scale_by_group(Handle, groupMask, timeScale);
    public void SetTimeScaleByHandle(int handle, float timeScale) => NativeMethods.efk_manager_set_time_scale_by_handle(Handle, handle, timeScale);
    public void SetAutoDrawing(int handle, bool autoDraw) => NativeMethods.efk_manager_set_auto_drawing(Handle, handle, autoDraw);
    public nint GetUserData(int handle) => NativeMethods.efk_manager_get_user_data(Handle, handle);
    public void SetUserData(int handle, nint userData) => NativeMethods.efk_manager_set_user_data(Handle, handle, userData);
    public void SetRandomSeed(int handle, int seed) => NativeMethods.efk_manager_set_random_seed(Handle, handle, seed);

    public void Flip() => NativeMethods.efk_manager_flip(Handle);
    public void Update(float deltaFrame = 1f) => NativeMethods.efk_manager_update(Handle, deltaFrame);

    public unsafe void Update(UpdateParameter parameter)
    {
        var native = new EfkUpdateParameter
        {
            DeltaFrame = parameter.DeltaFrame,
            UpdateInterval = parameter.UpdateInterval,
            SyncUpdate = parameter.SyncUpdate ? (byte)1 : (byte)0,
        };
        NativeMethods.efk_manager_update_ex(Handle, &native);
    }

    public void BeginUpdate() => NativeMethods.efk_manager_begin_update(Handle);
    public void EndUpdate() => NativeMethods.efk_manager_end_update(Handle);
    public void UpdateHandle(int handle, float deltaFrame = 1f) => NativeMethods.efk_manager_update_handle(Handle, handle, deltaFrame);
    public void UpdateHandleToMoveToFrame(int handle, float frame) => NativeMethods.efk_manager_update_handle_to_move_to_frame(Handle, handle, frame);

    public unsafe void Draw() => NativeMethods.efk_manager_draw(Handle, null);
    public unsafe void Draw(in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw(Handle, &native);
    }

    public unsafe void DrawBack() => NativeMethods.efk_manager_draw_back(Handle, null);
    public unsafe void DrawBack(in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw_back(Handle, &native);
    }

    public unsafe void DrawFront() => NativeMethods.efk_manager_draw_front(Handle, null);
    public unsafe void DrawFront(in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw_front(Handle, &native);
    }

    public unsafe void DrawHandle(int handle) => NativeMethods.efk_manager_draw_handle(Handle, handle, null);
    public unsafe void DrawHandle(int handle, in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw_handle(Handle, handle, &native);
    }

    public unsafe void DrawHandleBack(int handle) => NativeMethods.efk_manager_draw_handle_back(Handle, handle, null);
    public unsafe void DrawHandleBack(int handle, in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw_handle_back(Handle, handle, &native);
    }

    public unsafe void DrawHandleFront(int handle) => NativeMethods.efk_manager_draw_handle_front(Handle, handle, null);
    public unsafe void DrawHandleFront(int handle, in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        NativeMethods.efk_manager_draw_handle_front(Handle, handle, &native);
    }

    public unsafe bool GetIsCulled(int handle, in DrawParameter parameter)
    {
        var native = EfkDrawParameter.From(in parameter);
        return NativeMethods.efk_manager_get_is_culled(Handle, handle, &native);
    }

    public int CameraCullingMaskToShowAllEffects => NativeMethods.efk_manager_get_camera_culling_mask_to_show_all_effects(Handle);
    public int UpdateTime => NativeMethods.efk_manager_get_update_time(Handle);
    public int DrawTime => NativeMethods.efk_manager_get_draw_time(Handle);
    public DrawTime DrawTimeBreakdown => NativeMethods.efk_manager_get_draw_time_breakdown(Handle);
    public void LockRendering() => NativeMethods.efk_manager_lock_rendering(Handle);
    public void UnlockRendering() => NativeMethods.efk_manager_unlock_rendering(Handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_handle != 0)
        {
            NativeMethods.efk_manager_release(_handle);
            _handle = 0;
        }

        if (_collisionHandle.IsAllocated)
            _collisionHandle.Free();

        foreach (var gc in _removingHandles.Values)
        {
            if (gc.IsAllocated)
                gc.Free();
        }
        _removingHandles.Clear();

        GC.SuppressFinalize(this);
    }

    ~Manager() => Dispose();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte OnCollision(nint userData, Vector3 start, Vector3 end, Vector3* outPos, Vector3* outNormal)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not CollisionCallback cb)
                return 0;
            bool hit = cb(start, end, out Vector3 pos, out Vector3 normal);
            if (hit)
            {
                if (outPos != null) *outPos = pos;
                if (outNormal != null) *outNormal = normal;
            }
            return hit ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRemoving(nint userData, int handle, byte isRemovingManager)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is EffectRemovingCallback cb)
                cb(handle, isRemovingManager != 0);
        }
        catch { }
    }
}
