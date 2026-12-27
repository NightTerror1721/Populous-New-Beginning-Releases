using System;
using System.Collections.Generic;
using Populous.Core.Identity;

namespace Populous.Presentation.People
{
    /// <summary>How one kind of person looks: for each owner (neutral and tribes 1-8), its clips by name.</summary>
    public sealed class PersonLook
    {
        private readonly Dictionary<string, PersonClip>[] _clipsByOwner;
        private readonly PersonClip _fallback;
        private PersonClip[][] _resolved; // by owner: clips resolved by _resolvedBy, by slot (PoseClipTable.Resolve)
        private PoseClipTable _resolvedBy;

        /// <summary>A look; <paramref name="clipsByOwner"/> is indexed by the tribe's raw id (0 = neutral).</summary>
        public PersonLook(string id, Dictionary<string, PersonClip>[] clipsByOwner, PersonClip fallback)
        {
            if (clipsByOwner == null || clipsByOwner.Length != TribeId.MaxTribes + 1)
            {
                throw new ArgumentException("one clip table per owner (0 … " + TribeId.MaxTribes + ")", nameof(clipsByOwner));
            }

            Id = id;
            _clipsByOwner = clipsByOwner;
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        }

        /// <summary>
        /// Replaces <paramref name="owner"/>'s clips (raw id; a match whose shaman design differs, plan F19.4.5) and drops the
        /// resolved cache: call between matches, before the person tables are built again.
        /// </summary>
        public void SetOwnerClips(int owner, Dictionary<string, PersonClip> clips)
        {
            _clipsByOwner[owner] = clips ?? throw new ArgumentNullException(nameof(clips));
            _resolved = null;
        }

        /// <summary>"brave", "shaman"…</summary>
        public string Id { get; }

        /// <summary>Shown for a clip the look does not have.</summary>
        public PersonClip Fallback => _fallback;

        /// <summary>A clip of the look for an owner.</summary>
        public bool TryGetClip(TribeId tribe, string clip, out PersonClip result)
        {
            Dictionary<string, PersonClip> clips = _clipsByOwner[tribe.Raw];
            if (clips != null && clip != null && clips.TryGetValue(clip, out result))
            {
                return true;
            }

            result = null;
            return false;
        }

        /// <summary>A clip, or <see cref="Fallback"/> when the look has none of that name.</summary>
        public PersonClip GetClipOrFallback(TribeId tribe, string clip) => TryGetClip(tribe, clip, out PersonClip result) ? result : _fallback;

        /// <summary>Clips of the look for an owner.</summary>
        public int ClipCount(TribeId tribe) => _clipsByOwner[tribe.Raw]?.Count ?? 0;

        /// <summary>
        /// The cache of clips <paramref name="table"/> resolved for <paramref name="tribe"/> (<paramref name="slots"/> slots, null
        /// until resolved); another table starts a new cache. The clip tables change only through <see cref="SetOwnerClips"/>.
        /// </summary>
        public PersonClip[] ResolvedClips(PoseClipTable table, TribeId tribe, int slots)
        {
            if (_resolvedBy != table || _resolved == null)
            {
                _resolved = new PersonClip[_clipsByOwner.Length][];
                _resolvedBy = table;
            }

            PersonClip[] clips = _resolved[tribe.Raw];
            if (clips == null || clips.Length != slots)
            {
                clips = new PersonClip[slots];
                _resolved[tribe.Raw] = clips;
            }

            return clips;
        }
    }
}
