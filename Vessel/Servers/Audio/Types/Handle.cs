using System.Numerics;
using Vessel.FMOD;
using Vessel.FMOD.Studio;
using Vessel.Helper;

namespace Vessel.Servers.Audio;

public readonly struct AudioHandle
{
    private readonly EventInstance _instance;

    public AudioHandle() { }
    public AudioHandle(in EventInstance instance) { _instance = instance; }

    public GUID ID
    {
        get
        {
            if (_instance.isValid() &&
                _instance.getDescription(out var desc) == RESULT.OK &&
                desc.getID(out var id) == RESULT.OK)
                return id;
            return new();
        }
    }

    public string Path
    {
        get
        {
            if (_instance.isValid() &&
                _instance.getDescription(out var desc) == RESULT.OK &&
                desc.getPath(out var path) == RESULT.OK)
                return path;
            return string.Empty;
        }
    }

    public bool IsLooping
    {
        get
        {
            if (_instance.isValid() &&
                _instance.getDescription(out var desc) == RESULT.OK &&
                desc.isOneshot(out var oneshot) == RESULT.OK)
                return !oneshot;
            return false;
        }
    }

    public bool IsOneshot => !IsLooping;

    public bool IsPlaying
    {
        get
        {
            if (_instance.isValid() &&
                _instance.getPlaybackState(out var state) == RESULT.OK &&
                (state == PLAYBACK_STATE.PLAYING || state == PLAYBACK_STATE.STARTING))
                return true;
            return false;
        }
    }

    public bool IsStopping
    {
        get
        {
            if (_instance.isValid() &&
                _instance.getPlaybackState(out var state) == RESULT.OK &&
                (state == PLAYBACK_STATE.STOPPING || state == PLAYBACK_STATE.STOPPED))
                return true;
            return false;
        }
    }

    public Vector3 Position
    {
        get
        {
            if (_instance.isValid() && _instance.get3DAttributes(out var attr) == RESULT.OK)
                return attr.position.ToNumericsVector3();
            return Vector3.Zero;
        }
        set
        {
            if (_instance.isValid())
            {
                var attr = new ATTRIBUTES_3D
                {
                    position = value.ToFmodVector(),
                    velocity = default,
                    forward = Helper.Vector.Forward.ToFmodVector(),
                    up = Helper.Vector.Up.ToFmodVector()
                };
                Assert.FmodCondition(_instance.set3DAttributes(attr));
            }
        }
    }

    public float Volume
    {
        get
        {
            if (_instance.isValid() && _instance.getVolume(out float value) == RESULT.OK)
                return value;
            return 0.0f;
        }
        set
        {
            if (_instance.isValid())
                Assert.FmodCondition(_instance.setVolume(value));
        }
    }

    public void SetCallback(EVENT_CALLBACK callback, EVENT_CALLBACK_TYPE mask = EVENT_CALLBACK_TYPE.TIMELINE_MARKER)
    {
        if (_instance.isValid())
            _instance.setCallback(callback, mask);
    }

    public void Set(PARAMETER_ID id, float value)
    {
        if (_instance.isValid())
            _instance.setParameterByID(id, value);
    }

    public void Set(ulong id, float value)
    {
        if (_instance.isValid())
            _instance.setParameterByID(id.ToParameterId(), value);
    }

    public void Set((ulong ID, float Value) p) =>
        Set(p.ID, p.Value);

    public void Set(string id, float value)
    {
        if (_instance.isValid())
            _instance.setParameterByName(id, value);
    }

    public bool Has(string id) =>
        _instance.isValid() && _instance.getParameterByName(id, out _) == RESULT.OK;

    public void Play()
    {
        PlayNoRelease();
        Release();
    }

    public void PlayNoRelease()
    {
        if (_instance.isValid())
            Assert.FmodCondition(_instance.start());
    }

    public void Stop()
    {
        StopNoRelease();
        Release();
    }

    public void StopNoRelease()
    {
        if (_instance.isValid())
        {
            Assert.FmodCondition(_instance.getPlaybackState(out var state));

            if (state == PLAYBACK_STATE.STARTING ||
                state == PLAYBACK_STATE.PLAYING ||
                state == PLAYBACK_STATE.SUSTAINING)
            {
                Assert.FmodCondition(_instance.stop(STOP_MODE.ALLOWFADEOUT));
            }
        }
    }

    public void Release()
    {
        if (_instance.isValid())
            _instance.release();
    }

    public static implicit operator bool(AudioHandle handle) =>
        handle._instance.isValid();
}


