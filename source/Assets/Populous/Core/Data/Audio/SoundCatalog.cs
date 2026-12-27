using System;
using System.Collections.Generic;
using Populous.Data.Content;

namespace Populous.Data.Audio
{
    /// <summary>
    /// The sounds of a match, frozen after <see cref="Build"/>: the base <c>sounds.json</c> and the layers on top of it (mods,
    /// a campaign), a later layer replacing a sound of the same id in place. Names are interned to <see cref="SoundId"/> once;
    /// the players work with the ids (plan F14.2).
    /// </summary>
    public sealed class SoundCatalog
    {
        private readonly SoundDefinition[] _sounds;
        private readonly Dictionary<string, int> _index;
        private readonly Dictionary<string, ClipLoop> _loops;

        private SoundCatalog(SoundDefinition[] sounds, Dictionary<string, int> index, Dictionary<string, ClipLoop> loops)
        {
            _sounds = sounds;
            _index = index;
            _loops = loops;
        }

        /// <summary>Sounds.</summary>
        public int Count => _sounds.Length;

        /// <summary>The sound at <paramref name="index"/>.</summary>
        public SoundDefinition this[int index] => _sounds[index];

        /// <summary>
        /// Builds the catalogue of <paramref name="layers"/> (first = base). Every clip must exist when
        /// <paramref name="clipExists"/> is given (the clip table of the build, or a mod's files).
        /// </summary>
        /// <exception cref="ContentFormatException">A clip is unknown or a loop names an unknown clip; the path names the sound.</exception>
        public static SoundCatalog Build(IReadOnlyList<SoundSet> layers, Func<string, bool> clipExists = null)
        {
            if (layers == null)
            {
                throw new ArgumentNullException(nameof(layers));
            }

            var sounds = new List<SoundDefinition>();
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            var loops = new Dictionary<string, ClipLoop>(StringComparer.Ordinal);
            for (int l = 0; l < layers.Count; l++)
            {
                SoundSet layer = layers[l] ?? throw new ArgumentException("A null sound layer.", nameof(layers));
                for (int i = 0; i < layer.Sounds.Count; i++)
                {
                    SoundDefinition sound = layer.Sounds[i].Clone();
                    if (index.TryGetValue(sound.Id, out int at))
                    {
                        sounds[at] = sound;
                    }
                    else
                    {
                        index[sound.Id] = sounds.Count;
                        sounds.Add(sound);
                    }
                }

                for (int i = 0; i < layer.Loops.Count; i++)
                {
                    loops[layer.Loops[i].Clip] = layer.Loops[i];
                }
            }

            if (clipExists != null)
            {
                for (int s = 0; s < sounds.Count; s++)
                {
                    CheckClips(sounds[s].Clips, "clips", sounds[s].Id, clipExists);
                    CheckClips(sounds[s].OtherClips, "other", sounds[s].Id, clipExists);
                }

                foreach (KeyValuePair<string, ClipLoop> loop in loops)
                {
                    if (!clipExists(loop.Key))
                    {
                        throw new ContentFormatException("clipLoops[" + loop.Key + "]", "unknown clip \"" + loop.Key + "\"");
                    }
                }
            }

            return new SoundCatalog(sounds.ToArray(), index, loops);
        }

        /// <summary>The id of sound <paramref name="name"/>.</summary>
        public bool TryGet(string name, out SoundId sound)
        {
            if (name != null && _index.TryGetValue(name, out int i))
            {
                sound = new SoundId(i);
                return true;
            }

            sound = SoundId.None;
            return false;
        }

        /// <summary>The id of sound <paramref name="name"/>, or <see cref="SoundId.None"/>.</summary>
        public SoundId IdOf(string name) => TryGet(name, out SoundId sound) ? sound : SoundId.None;

        /// <summary>The definition of <paramref name="sound"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">None, or not of this catalogue.</exception>
        public SoundDefinition Get(SoundId sound)
        {
            if (sound.Value < 0 || sound.Value >= _sounds.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(sound));
            }

            return _sounds[sound.Value];
        }

        /// <summary>The loop of clip <paramref name="clip"/>, when it has one.</summary>
        public bool TryGetLoop(string clip, out ClipLoop loop) => _loops.TryGetValue(clip ?? string.Empty, out loop);

        private static void CheckClips(string[] clips, string field, string id, Func<string, bool> clipExists)
        {
            for (int c = 0; c < clips.Length; c++)
            {
                if (!clipExists(clips[c]))
                {
                    throw new ContentFormatException("sounds[" + id + "]." + field + "[" + c + "]", "unknown clip \"" + clips[c] + "\"");
                }
            }
        }
    }
}
