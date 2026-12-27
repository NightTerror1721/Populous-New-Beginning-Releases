using System;
using Populous.Core.Identity;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>The appearance of every owner; neutral and tribes missing from the manifest get a grey placeholder.</summary>
    public sealed class TribeAppearanceSet
    {
        private static readonly TribeAppearance Neutral = new TribeAppearance("tribes.neutral", new Color(0.6f, 0.6f, 0.6f));

        private readonly TribeAppearance[] _byOwner;

        /// <summary>A set; <paramref name="byOwner"/> is indexed by raw tribe id (0 = neutral), nulls allowed.</summary>
        public TribeAppearanceSet(TribeAppearance[] byOwner)
        {
            if (byOwner == null || byOwner.Length != TribeId.MaxTribes + 1)
            {
                throw new ArgumentException("one entry per owner (0 … " + TribeId.MaxTribes + ")", nameof(byOwner));
            }

            _byOwner = byOwner;
        }

        /// <summary>The appearance of an owner.</summary>
        public TribeAppearance Get(TribeId tribe) => _byOwner[tribe.Raw] ?? Neutral;

        /// <summary>Takes every owner's appearance of <paramref name="other"/> (a new match's palette; holders keep this set).</summary>
        public void CopyFrom(TribeAppearanceSet other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            Array.Copy(other._byOwner, _byOwner, _byOwner.Length);
        }

        /// <summary>True when the manifest listed the tribe.</summary>
        public bool Has(TribeId tribe) => _byOwner[tribe.Raw] != null;
    }
}
