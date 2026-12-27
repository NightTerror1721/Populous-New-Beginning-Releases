using System;
using System.Collections.Generic;
using System.IO;
using Populous.Audio.Clips;
using Populous.Conversion.Audio;
using Populous.Conversion.Pack;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>
    /// The sounds of a pack, each made the first time it plays. The long pieces of music have a family each, read when asked for;
    /// only the last <see cref="DronesKept"/> stay in memory. The 1.5's Ogg music goes through <see cref="OggClips"/>; any other file
    /// kept as it is (not PCM) is known but gives no clip.
    /// </summary>
    internal sealed class PackAudioClips : IAudioClipSource, IDisposable
    {
        /// <summary>One plays while the next one is asked for.</summary>
        internal const int DronesKept = 2;

        private readonly PackFamilyReader _family;
        private readonly Func<int, PackFamilyReader> _drones;
        private readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, AudioClip> _made = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly List<(int Index, AudioClip Clip)> _long = new List<(int Index, AudioClip Clip)>();

        /// <summary>The clips of <paramref name="family"/>; <paramref name="drones"/> opens the family of a long piece, or gives null.</summary>
        public PackAudioClips(PackFamilyReader family, Func<int, PackFamilyReader> drones)
        {
            _family = family;
            _drones = drones;
            foreach (string key in family.Keys)
            {
                bool sound = family.KindOf(key) == PackEntryKind.Sound;
                _keys.Add(sound ? key : Path.ChangeExtension(key, null));
            }
        }

        /// <inheritdoc/>
        public bool Contains(string key) => key != null && (_keys.Contains(key) || MusicConverter.DroneOf(key) >= 0);

        /// <inheritdoc/>
        public bool TryGetClip(string key, out AudioClip clip)
        {
            clip = null;
            if (key == null || _made.TryGetValue(key, out clip))
            {
                return clip != null;
            }

            int drone = MusicConverter.DroneOf(key);
            if (drone >= 0)
            {
                clip = Drone(drone);
            }
            else if (_family.Contains(key, PackEntryKind.Sound))
            {
                clip = Make(key, _family.Sound(key));
                _made.Add(key, clip);
            }
            else if (_family.Contains(key + MusicConverter.RemasterExtension, PackEntryKind.Data))
            {
                clip = OggClips.Make(_family.Data(key + MusicConverter.RemasterExtension), PackTextures.NameOf(key), false);
                _made.Add(key, clip); // null too: a file that cannot be read is not tried at each beat
            }

            return clip != null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (AudioClip clip in _made.Values)
            {
                UnityObjects.Destroy(clip);
            }

            foreach ((int Index, AudioClip Clip) drone in _long)
            {
                UnityObjects.Destroy(drone.Clip);
            }

            _made.Clear();
            _long.Clear();
        }

        private AudioClip Drone(int index)
        {
            for (int i = 0; i < _long.Count; i++)
            {
                if (_long[i].Index == index)
                {
                    (int Index, AudioClip Clip) known = _long[i];
                    _long.RemoveAt(i);
                    _long.Add(known);
                    return known.Clip;
                }
            }

            string key = MusicConverter.DroneKey(index);
            PackFamilyReader family = _drones(index);
            AudioClip clip = family == null ? null : LongClip(family, key);
            if (clip == null)
            {
                return null;
            }

            if (_long.Count == DronesKept)
            {
                UnityObjects.Destroy(_long[0].Clip);
                _long.RemoveAt(0);
            }

            _long.Add((index, clip));
            return clip;
        }

        private static AudioClip LongClip(PackFamilyReader family, string key)
        {
            string remaster = key + MusicConverter.RemasterExtension;
            if (family.Contains(remaster, PackEntryKind.Data))
            {
                return OggClips.Make(family.Data(remaster), PackTextures.NameOf(key), true);
            }

            if (!family.Contains(key, PackEntryKind.Sound))
            {
                return null;
            }

            SoundData sound = family.Sound(key);
            var reader = new SampleStream(sound.Samples, sound.Channels);
            AudioClip clip = AudioClip.Create(PackTextures.NameOf(key), sound.Samples.Length / sound.Channels, sound.Channels, sound.Frequency, true,
                reader.Read, reader.MoveTo);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        private static AudioClip Make(string key, SoundData sound)
        {
            var samples = new float[sound.Samples.Length];
            new SampleStream(sound.Samples, sound.Channels).Read(samples);
            AudioClip clip = AudioClip.Create(PackTextures.NameOf(key), samples.Length / sound.Channels, sound.Channels, sound.Frequency, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
