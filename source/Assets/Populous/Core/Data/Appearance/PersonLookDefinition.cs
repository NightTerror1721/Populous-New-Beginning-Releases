using System;
using System.Collections.Generic;
using Populous.Data.Definitions;

namespace Populous.Data.Appearance
{
    /// <summary>How one kind of person looks: its clips, each name at most once.</summary>
    public sealed class PersonLookDefinition
    {
        private readonly PersonClipDefinition[] _clips;

        /// <summary>A look.</summary>
        /// <exception cref="ArgumentException">Invalid id, no clips, a null clip or a clip name twice.</exception>
        public PersonLookDefinition(string id, IReadOnlyList<PersonClipDefinition> clips)
        {
            Id = DefinitionId.Require(id, "look");
            if (clips == null || clips.Count == 0)
            {
                throw new ArgumentException("look " + id + " has no clips");
            }

            _clips = new PersonClipDefinition[clips.Count];
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < clips.Count; i++)
            {
                _clips[i] = clips[i] ?? throw new ArgumentException("look " + id + ": clip " + i + " is null");
                if (!names.Add(clips[i].Name))
                {
                    throw new ArgumentException("look " + id + ": clip \"" + clips[i].Name + "\" is listed twice");
                }
            }
        }

        /// <summary>"brave", "shaman", "unclassified"…</summary>
        public string Id { get; }

        /// <summary>In file order.</summary>
        public IReadOnlyList<PersonClipDefinition> Clips => _clips;

        /// <summary>A clip by name, or null.</summary>
        public PersonClipDefinition FindClip(string name)
        {
            for (int i = 0; i < _clips.Length; i++)
            {
                if (_clips[i].Name == name)
                {
                    return _clips[i];
                }
            }

            return null;
        }
    }
}
