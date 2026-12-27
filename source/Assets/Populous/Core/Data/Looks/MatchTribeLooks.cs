using System;
using Populous.Core.Identity;

namespace Populous.Data.Looks
{
    /// <summary>
    /// The resolved looks of a match (plan F19.4), one per tribe 1 … 8 (<see cref="TribeLookResolver"/>). Part of the match
    /// setup and of replays: the building styles reach the simulation. Neutral has no look (layer 0, never coloured). Immutable.
    /// </summary>
    public sealed class MatchTribeLooks : IEquatable<MatchTribeLooks>
    {
        /// <summary>
        /// Colour ids of the shipped defaults, tribe 1 … 8: the four originals, then cyan, magenta, orange, maroon.
        /// <see cref="Classic"/> uses them where no content is loaded (tests, benchmarks).
        /// </summary>
        public static readonly string[] DefaultColourIds = { "blue", "red", "yellow", "green", "cyan", "magenta", "orange", "maroon" };

        private readonly TribeLook[] _byTribe;

        /// <summary>Looks of tribes 1 … 8, indexed by <see cref="TribeId.Index"/>.</summary>
        /// <exception cref="ArgumentException">Not one look per tribe, or a missing one.</exception>
        public MatchTribeLooks(TribeLook[] byTribe)
        {
            if (byTribe == null || byTribe.Length != TribeId.MaxTribes)
            {
                throw new ArgumentException("one look per tribe (" + TribeId.MaxTribes + ")", nameof(byTribe));
            }

            _byTribe = new TribeLook[TribeId.MaxTribes];
            for (int i = 0; i < _byTribe.Length; i++)
            {
                if (byTribe[i].IsNone)
                {
                    throw new ArgumentException("tribe " + (i + 1) + " has no look", nameof(byTribe));
                }

                _byTribe[i] = byTribe[i];
            }
        }

        /// <summary>
        /// The default looks: shaman = tribe, style = tribe (tribes 1-4 the original slots, 5-8 the new styles), colours
        /// <see cref="DefaultColourIds"/>. Equal to the shipped <c>tribes.json</c> defaults.
        /// </summary>
        public static MatchTribeLooks Classic { get; } = BuildClassic();

        /// <summary>The look of a tribe (not neutral).</summary>
        /// <exception cref="ArgumentException">Neutral.</exception>
        public TribeLook Get(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                throw new ArgumentException("neutral has no look", nameof(tribe));
            }

            return _byTribe[tribe.Index];
        }

        /// <summary>Layer (0 … 7) of the models an owner's buildings use; neutral → 0.</summary>
        public int BuildingLayerOf(TribeId owner) => owner.IsNeutral ? 0 : _byTribe[owner.Index].BuildingLayer;

        /// <summary>Layer of the owner with raw id <paramref name="ownerRaw"/> (0 = neutral).</summary>
        public int BuildingLayerOf(int ownerRaw) => ownerRaw <= 0 || ownerRaw > TribeId.MaxTribes ? 0 : _byTribe[ownerRaw - 1].BuildingLayer;

        public bool Equals(MatchTribeLooks other)
        {
            if (other == null)
            {
                return false;
            }

            for (int i = 0; i < _byTribe.Length; i++)
            {
                if (!_byTribe[i].Equals(other._byTribe[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => Equals(obj as MatchTribeLooks);

        public override int GetHashCode()
        {
            int hash = 17;
            for (int i = 0; i < _byTribe.Length; i++)
            {
                hash = (hash * 31) ^ _byTribe[i].GetHashCode();
            }

            return hash;
        }

        private static MatchTribeLooks BuildClassic()
        {
            var looks = new TribeLook[TribeId.MaxTribes];
            for (int i = 0; i < looks.Length; i++)
            {
                looks[i] = new TribeLook(DefaultColourIds[i], i + 1, (i % TribeLook.BuildingStyles) + 1);
            }

            return new MatchTribeLooks(looks);
        }
    }
}
