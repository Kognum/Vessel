using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public abstract class SoundPlayer : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    protected unsafe SoundPlayer()
    {
        _gcHandle = GCHandle.Alloc(this);
        var callbacks = new EfkSoundPlayerCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            Play = &OnPlay,
            Stop = &OnStop,
            Pause = &OnPause,
            CheckPlaying = &OnCheckPlaying,
            StopTag = &OnStopTag,
            PauseTag = &OnPauseTag,
            CheckPlayingTag = &OnCheckPlayingTag,
            StopAll = &OnStopAll,
        };
        _nativeHandle = NativeMethods.efk_sound_player_create(&callbacks);
    }

    public abstract nuint Play(nuint tag, in SoundInstanceParameter parameter);
    public abstract void Stop(nuint handle, nuint tag);
    public abstract void Pause(nuint handle, nuint tag, bool pause);
    public abstract bool CheckPlaying(nuint handle, nuint tag);
    public abstract void StopTag(nuint tag);
    public abstract void PauseTag(nuint tag, bool pause);
    public abstract bool CheckPlayingTag(nuint tag);
    public abstract void StopAll();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_sound_player_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~SoundPlayer() => Dispose(false);

    private static SoundPlayer? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as SoundPlayer;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnPlay(nint userData, nuint tag, EfkSoundInstanceParameter* parameter)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null || parameter == null)
                return 0;
            SoundInstanceParameter p = parameter->ToPublic();
            return self.Play(tag, in p);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnStop(nint userData, nuint handle, nuint tag)
    {
        try { GetInstance(userData)?.Stop(handle, tag); } catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnPause(nint userData, nuint handle, nuint tag, byte pause)
    {
        try { GetInstance(userData)?.Pause(handle, tag, pause != 0); } catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnCheckPlaying(nint userData, nuint handle, nuint tag)
    {
        try { return GetInstance(userData)?.CheckPlaying(handle, tag) == true ? (byte)1 : (byte)0; } catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnStopTag(nint userData, nuint tag)
    {
        try { GetInstance(userData)?.StopTag(tag); } catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnPauseTag(nint userData, nuint tag, byte pause)
    {
        try { GetInstance(userData)?.PauseTag(tag, pause != 0); } catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnCheckPlayingTag(nint userData, nuint tag)
    {
        try { return GetInstance(userData)?.CheckPlayingTag(tag) == true ? (byte)1 : (byte)0; } catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnStopAll(nint userData)
    {
        try { GetInstance(userData)?.StopAll(); } catch { }
    }
}
