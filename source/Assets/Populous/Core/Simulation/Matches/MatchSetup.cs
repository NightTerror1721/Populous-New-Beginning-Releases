using System;
using System.Text;
using Populous.Core.Hashing;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Looks;
using Populous.Data.Timing;

namespace Populous.Simulation.Matches
{
    /// <summary>
    /// Everything a match is built from: the level, the game's definitions, the random seed, the tick rate and the match options. With
    /// the command list it is all a replay needs to rebuild the same match (F4.7).
    /// </summary>
    public sealed class MatchSetup
    {
        /// <summary>A setup.</summary>
        /// <exception cref="ArgumentNullException">The level or the definitions are null.</exception>
        /// <exception cref="ArgumentException">The rate is <c>default</c>.</exception>
        public MatchSetup(LevelDefinition level, GameDefinitions definitions, ulong seed, TickRate rate, bool cheatsAllowed = false,
            MatchOptions options = null, MatchTribeLooks looks = null)
        {
            Looks = looks ?? MatchTribeLooks.Classic;
            Options = options ?? MatchOptions.Default;
            CheatsAllowed = cheatsAllowed;
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            if (!rate.IsValid)
            {
                throw new ArgumentException("the tick rate is not valid", nameof(rate));
            }

            Seed = seed;
            Rate = rate;
        }

        private uint _levelHash;
        private bool _levelHashed;

        /// <summary>The level played.</summary>
        public LevelDefinition Level { get; }

        /// <summary>
        /// Hash of the level's content (xxHash32 of its JSON text, computed once on first use): a replay of a
        /// level that changed since it was recorded is refused (F4.7).
        /// </summary>
        public uint LevelHash
        {
            get
            {
                if (!_levelHashed)
                {
                    // The JSON text, not the binary file: the file may be Deflate-compressed, and Deflate output is
                    // not canonical across zlib versions, so the same level could hash differently.
                    var hasher = new StateHasher(0);
                    hasher.Add(new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(LevelSerializer.ToJson(Level))));
                    _levelHash = hasher.Finish();
                    _levelHashed = true;
                }

                return _levelHash;
            }
        }

        /// <summary>Units, buildings, spells and rules of the game.</summary>
        public GameDefinitions Definitions { get; }

        /// <summary>Seed of the gameplay random stream.</summary>
        public ulong Seed { get; }

        /// <summary>Whether cheat commands are accepted (the viewer and development builds; never in normal play).</summary>
        public bool CheatsAllowed { get; }

        /// <summary>Ticks per second of the match.</summary>
        public TickRate Rate { get; }

        /// <summary>The match options (the box limit, plan F6, D24), written in replays.</summary>
        public MatchOptions Options { get; }

        /// <summary>
        /// The tribes' resolved looks (plan F19.4: <see cref="TribeLookResolver"/>; <see cref="MatchTribeLooks.Classic"/> when
        /// none were given), written in replays: the building styles are simulation data.
        /// </summary>
        public MatchTribeLooks Looks { get; }

        /// <summary>The skirmish setup <see cref="Level"/> was built from (plan F19.5.7), kept in replays; null otherwise.</summary>
        public Populous.Data.Skirmish.SkirmishSetup Skirmish { get; set; }

        /// <summary>
        /// The piece registry the content is compiled with (plan F10.1): null = the built-in pieces. A host that registers more
        /// pieces (tests, the F15 script host) sets a frozen registry here before the match is created.
        /// </summary>
        public Pieces.PieceRegistry Pieces { get; set; }

        /// <summary>
        /// Extensions attached when the match is created, in order (the computer AI, plan F15.2). Empty by default: a match
        /// without them (replays, most tests) runs the simulation alone.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<IMatchExtension> Extensions { get; set; } = Array.Empty<IMatchExtension>();
    }
}
