using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Audio.Clips
{
    /// <summary>
    /// The only audio ScriptableObject: clip key ("original/sfx/015_chop1") → imported clip, for the sounds shipped with the
    /// game. A cache the editor regenerates after <c>Populous &gt; Import original content &gt; Import audio</c>, never edited
    /// by hand (plan F14.1).
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/Audio/Built-in clips", fileName = "BuiltInAudioClips")]
    public sealed class BuiltInAudioClips : ScriptableObject, IAudioClipSource
    {
        /// <summary>Where the editor keeps the table (built by <c>BuiltInAudioClipsBuilder</c>).</summary>
        public const string AssetPath = "Assets/Populous/Content/Audio/BuiltInAudioClips.asset";

        /// <summary>One row of the table.</summary>
        [Serializable]
        public struct Entry
        {
            /// <summary>Clip key.</summary>
            public string Key;

            /// <summary>The clip.</summary>
            public AudioClip Clip;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<string, AudioClip> _byKey;

        /// <summary>Clips in the table.</summary>
        public int Count => _entries.Count;

        /// <summary>Replaces the table (editor builder only).</summary>
        public void SetEntries(IEnumerable<Entry> entries)
        {
            _entries = new List<Entry>(entries ?? Array.Empty<Entry>());
            _entries.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            _byKey = null;
        }

        /// <inheritdoc />
        public bool Contains(string key) => key != null && Index().ContainsKey(key);

        /// <inheritdoc />
        public bool TryGetClip(string key, out AudioClip clip)
        {
            clip = null;
            return key != null && Index().TryGetValue(key, out clip) && clip != null;
        }

        private Dictionary<string, AudioClip> Index()
        {
            if (_byKey == null)
            {
                _byKey = new Dictionary<string, AudioClip>(_entries.Count, StringComparer.Ordinal);
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (!string.IsNullOrEmpty(_entries[i].Key))
                    {
                        _byKey[_entries[i].Key] = _entries[i].Clip;
                    }
                }
            }

            return _byKey;
        }
    }
}
