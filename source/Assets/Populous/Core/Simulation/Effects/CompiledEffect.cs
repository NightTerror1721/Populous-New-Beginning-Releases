using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>A compiled effect definition.</summary>
    public sealed class CompiledEffect
    {
        /// <summary>Progress words a condition gets (tribe raw 0 … 8).</summary>
        public const int ProgressWords = 9;

        internal CompiledEffect(string id)
        {
            Id = id;
        }

        /// <summary>Definition id.</summary>
        public string Id { get; }

        /// <summary>Lifetime in turns (0 = none).</summary>
        public int LifetimeTurns { get; internal set; }

        /// <summary>True when it stays once its phases are done, until something ends it.</summary>
        public bool Persistent { get; internal set; }

        /// <summary>Its tags (matched by other systems, such as the site levelling).</summary>
        public string[] Tags { get; internal set; } = Array.Empty<string>();

        /// <summary>Cells within which its owner may remove it (−1: the owner cannot).</summary>
        public int OwnerRemovalRange { get; internal set; } = -1;

        /// <summary>The cue its owner's removal plays at its cell centre, or −1.</summary>
        public int OwnerRemovalCue { get; internal set; } = -1;

        /// <summary>True when the effect has tag <paramref name="tag"/>.</summary>
        public bool HasTag(string tag)
        {
            for (int i = 0; i < Tags.Length; i++)
            {
                if (string.Equals(Tags[i], tag, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Anchor.</summary>
        public EffectAnchor Anchor { get; internal set; }

        /// <summary>Mover piece, or none.</summary>
        public CompiledPiece Mover { get; internal set; }

        /// <summary>Offset of the mover's state.</summary>
        public int MoverStateOffset { get; internal set; }

        /// <summary>End condition, or none.</summary>
        public CompiledPiece End { get; internal set; }

        /// <summary>Offset of the end condition's progress and state.</summary>
        public int EndStateOffset { get; internal set; }

        /// <summary>First phase index.</summary>
        public int FirstPhase { get; internal set; }

        /// <summary>Phases.</summary>
        public int PhaseCount { get; internal set; }

        /// <summary>State words per instance.</summary>
        public int StateWords { get; internal set; }

        /// <summary>Instance parameters.</summary>
        public int ParamCount { get; internal set; }

        /// <summary>Compiled default of each parameter.</summary>
        public int[] ParamDefaults { get; internal set; } = Array.Empty<int>();

        /// <summary>For each parameter, above 0: an instance not given a value draws one in 0 … this − 1 from its stream.</summary>
        public int[] ParamRolls { get; internal set; } = Array.Empty<int>();

        /// <summary>For each rolled parameter: the value kept is (roll − draw) % roll, the turns until the draw comes round.</summary>
        public bool[] ParamCountdowns { get; internal set; } = Array.Empty<bool>();

        /// <summary>Parameters a spawn must give.</summary>
        public bool[] ParamRequired { get; internal set; } = Array.Empty<bool>();

        /// <summary>Parameter names (for errors and scripts).</summary>
        public string[] ParamNames { get; internal set; } = Array.Empty<string>();

        /// <summary>Start of the effect's argument region in the pool.</summary>
        public int ArgsStart { get; internal set; }

        /// <summary>Ints in the region.</summary>
        public int ArgsLength { get; internal set; }

        /// <summary>Region-relative slots to patch per instance, and their parameter.</summary>
        public (int Offset, int Param)[] Patches { get; internal set; } = Array.Empty<(int, int)>();

        /// <summary>True when an instance needs its own argument copy (it has parameters used in arguments or step times).</summary>
        public bool HasInstanceArgs => ParamCount > 0;
    }
}
