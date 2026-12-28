using System.Numerics;
using Vessel.FMOD;
using Vessel.FMOD.Studio;
using Vessel.Helper;
using Vessel.Servers.Audio;

namespace Vessel.Servers;

public static partial class AudioServer
{
    public static class Studio
    {
        private static readonly List<Bank> _banks = new();
        private static readonly Dictionary<string, GUID> _events = new();
        private static readonly Dictionary<string, GUID> _buses = new();

        public static void LoadBankDirectory(string directory)
        {
            if (!_studioSystem.isValid() || !Directory.Exists(directory))
                return;

            foreach (var file in Directory.EnumerateFiles(directory))
            {
                if (file.EndsWith(".strings.bank"))
                    LoadBank(file);
            }

            foreach (var file in Directory.EnumerateFiles(directory))
            {
                if (file.EndsWith(".bank") && !file.EndsWith(".strings.bank"))
                    LoadBank(file);
            }
        }

        public static void LoadBank(string path)
        {
            if (!_studioSystem.isValid())
                return;

            Assert.FmodCondition(_studioSystem.loadBankFile(path, LOAD_BANK_FLAGS.NORMAL, out var bank));

            _banks.Add(bank);
            bank.getEventList(out var evs);
            bank.getBusList(out var bs);

            foreach (var ev in evs)
            {
                if (ev.isValid())
                {
                    ev.getPath(out var eventPath);
                    ev.getID(out var eventID);
                    _events[eventPath] = eventID;
                }
            }

            foreach (var bus in bs)
            {
                if (bus.isValid())
                {
                    bus.getPath(out var busPath);
                    bus.getID(out var busID);
                    _buses[busPath] = busID;
                }
            }
        }

        public static void Unload()
        {
            foreach (var bank in _banks)
            {
                if (bank.isValid())
                    bank.unload();
            }
            _banks.Clear();
            _events.Clear();
            _buses.Clear();
        }

        public static AudioHandle CreateEvent(in GUID id, in Vector3 position)
        {
            var handle = CreateEvent(id);
            handle.Position = position;
            return handle;
        }
        public static AudioHandle CreateEvent(in GUID id)
        {
            if (!_studioSystem.isValid())
                return new();

            if (id.Data1 != 0 || id.Data2 != 0 || id.Data3 != 0 || id.Data4 != 0)
            {
                var result = _studioSystem.getEventByID(id, out var desc);
                if (result != RESULT.OK)
                {
                    Log.Warning($"AudioServer.Studio: Failed to create Audio Event Instance: {result}");
                    return new AudioHandle();
                }

                return CreateEvent(desc);
            }

            return new();
        }
        public static AudioHandle CreateEvent(string path)
        {
            if (!_studioSystem.isValid())
                return new();

            if (!string.IsNullOrEmpty(path) && _events.TryGetValue(path, out var id))
                return CreateEvent(id);

            Log.Warning($"AudioServer.Studio: Audio Event '{path}' doesn't exist.");
            return new();
        }
        private static AudioHandle CreateEvent(in EventDescription desc)
        {
            var result = desc.createInstance(out var instance);
            if (result != RESULT.OK)
            {
                Log.Warning($"AudioServer.Studio: Failed to create Audio Event Instance: {result}");
                return new AudioHandle();
            }

            return new AudioHandle(instance);
        }

        public static AudioHandle PlayEvent(in GUID id, Vector3? position = null, float volume = 1.0f)
        {
            var handle = CreateEvent(id);
            if (position.HasValue)
                handle.Position = position.Value;
            handle.Volume = volume;
            handle.Play();
            return handle;
        }
        public static AudioHandle PlayEvent(string ev, Vector3? position = null, float volume = 1.0f)
        {
            var handle = CreateEvent(ev);
            if (position.HasValue)
                handle.Position = position.Value;
            handle.Volume = volume;
            handle.Play();
            return handle;
        }

        public static void StopAllEvents(bool immediate = false)
        {
            if (!_studioSystem.isValid())
                return;

            var mode = immediate ? STOP_MODE.IMMEDIATE : STOP_MODE.ALLOWFADEOUT;
            if (_studioSystem.getBus("bus:/", out var masterBus) == RESULT.OK)
                masterBus.stopAllEvents(mode);
        }

        public static void StopBus(string name, bool immediate = false)
        {
            if (!_studioSystem.isValid())
                return;

            var mode = immediate ? STOP_MODE.IMMEDIATE : STOP_MODE.ALLOWFADEOUT;
            if (_studioSystem.getBus(name, out var bus) == RESULT.OK)
                bus.stopAllEvents(mode);
        }

        public static void SetBusPaused(string name, bool paused)
        {
            if (!_studioSystem.isValid())
                return;

            if (_studioSystem.getBus(name, out var bus) == RESULT.OK)
                bus.setPaused(paused);
        }

        public static void SetBusVolume(GUID busGuid, float value)
        {
            if (!_studioSystem.isValid())
                return;

            if (_studioSystem.getBusByID(busGuid, out var bus) == RESULT.OK)
                bus.setVolume(value);
        }

        public static void SetBusVolume(string busName, float value)
        {
            if (!_studioSystem.isValid())
                return;

            if (_buses.TryGetValue(busName, out var id) &&
                _studioSystem.getBusByID(id, out var bus) == RESULT.OK)
                bus.setVolume(value);
        }

        public static void SetVcaVolume(string vcaName, float value)
        {
            if (!_studioSystem.isValid())
                return;

            if (_studioSystem.getVCA(vcaName, out var vca) == RESULT.OK)
                vca.setVolume(value);
        }

        public static EventDescription GetEventByID(in GUID id)
        {
            if (!_studioSystem.isValid())
                return new();

            if (_studioSystem.getEventByID(id, out var desc) == RESULT.OK)
                return desc;
            return new();
        }

        public static void SetParameter(string id, float value)
        {
            if (!_studioSystem.isValid())
                return;

            _studioSystem.setParameterByName(id, value);
        }
    }
}
