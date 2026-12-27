using System;
using System.Collections.Generic;
using Populous.Core.Spatial;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Reincarnation sites: <c>economy.reincarnation</c>. Distances in cells unless the key says units, heights in height
    /// units, times in turns. <see cref="Pillars"/> are cell offsets from the centre.
    /// </summary>
    public sealed class ReincarnationRules : IntRuleSet
    {
        /// <summary>Keys in file order (the pillars are apart).</summary>
        public static readonly string[] KeyNames =
        {
            "areaCells", "revealCells", "pillarCells", "moveHeightCells", "moveHeightRaise", "heightRound", "minHeight", "maxHeight",
            "rebirthWaveTurns", "pillarRiseTurns", "pillarSinkTurns", "pillarDepth", "pillarSinkEvery", "moveReachUnits", "movePoseTurns",
            "moveWaveMinTurns", "moveShotTurns", "pillarTilt", "pillarRiseTiltStep", "pillarSinkTiltStep", "moveHeightBack",
        };

        private static readonly CellCoord[] OriginalPillars =
        {
            new CellCoord(0, 3), new CellCoord(2, 2), new CellCoord(3, 0), new CellCoord(2, -2), new CellCoord(0, -3),
            new CellCoord(-2, -2), new CellCoord(-3, 0), new CellCoord(-2, 2),
        };

        private readonly CellCoord[] _pillars;

        /// <summary>The pillars' scenery (the original scenery 12 <c>RS_PILLAR</c>).</summary>
        public const string OriginalPillarScenery = "pillar";

        /// <summary>Effect of the wave of a moved site (<c>waves.move</c>): it converts the wild people (option 1).</summary>
        public const string OriginalMoveWave = "site-wave-convert";

        /// <summary>Effect of the wave before a rebirth (<c>waves.rebirth</c>): it scares the enemies (option 2).</summary>
        public const string OriginalRebirthWave = "site-wave-scare";

        /// <summary>Projectile the shaman shoots to each pillar slot when she moves the site (<c>moveShot</c>; in the original:
        /// shot model 1).</summary>
        public const string OriginalMoveShot = "bolt-of-light";

        /// <summary>Effect where that shot lands (<c>pillarLanding</c>).</summary>
        public const string OriginalPillarLanding = "site-pillar";

        /// <summary>The rules (values in <see cref="KeyNames"/> order), the pillar offsets, the wave effects, the pillar scenery and the move's shot and landing (null = the original's).</summary>
        /// <exception cref="ArgumentException">A wrong value count, a negative value or more than 64 pillars.</exception>
        public ReincarnationRules(IReadOnlyList<int> values, IReadOnlyList<CellCoord> pillars, string moveWave = null, string rebirthWave = null,
            string pillarScenery = null, string moveShot = null, string pillarLanding = null)
            : base("economy.reincarnation", KeyNames, values)
        {
            MoveShot = string.IsNullOrEmpty(moveShot) ? OriginalMoveShot : moveShot;
            PillarLanding = string.IsNullOrEmpty(pillarLanding) ? OriginalPillarLanding : pillarLanding;
            PillarScenery = string.IsNullOrEmpty(pillarScenery) ? OriginalPillarScenery : pillarScenery;
            MoveWave = string.IsNullOrEmpty(moveWave) ? OriginalMoveWave : moveWave;
            RebirthWave = string.IsNullOrEmpty(rebirthWave) ? OriginalRebirthWave : rebirthWave;
            int count = pillars?.Count ?? 0;
            if (count > 64)
            {
                throw new ArgumentException("economy.reincarnation: at most 64 pillars");
            }

            _pillars = new CellCoord[count];
            for (int i = 0; i < count; i++)
            {
                _pillars[i] = pillars[i];
            }
        }

        /// <summary>The original's numbers and its eight pillars on a ring of 3 cells.</summary>
        public static ReincarnationRules Original { get; } =
            new ReincarnationRules(new[] { 3, 7, 3, 10, 10, 64, 64, 1024, 5, 16, 32, 256, 8, 120, 12, 10, 2, 256, 32, 16, 3 }, OriginalPillars);

        /// <summary>Cells within this distance of the centre (and their neighbours) are the site's area.</summary>
        public int AreaCells => Value(0);

        /// <summary>The owner sees this far around the site (fog, F13).</summary>
        public int RevealCells => Value(1);

        /// <summary>Ring of the pillars (the view).</summary>
        public int PillarCells => Value(2);

        /// <summary>
        /// Side of the square of points averaged for the height of a moved site (in the original: 10, from
        /// <see cref="MoveHeightBack"/> before the centre, so cells −3 … +6: off-centre, as the original).
        /// </summary>
        public int MoveHeightCells => Value(3);

        /// <summary>Cells before the centre, on both axes, where the averaged square starts (3; 5 with 11 would centre it).</summary>
        public int MoveHeightBack => Value(20);

        /// <summary>Added to that average.</summary>
        public int MoveHeightRaise => Value(4);

        /// <summary>A wave rounds the site height to the nearest multiple of this (in the original: 64).</summary>
        public int HeightRound => Value(5);

        /// <summary>Lowest site height a wave keeps (64).</summary>
        public int MinHeight => Value(6);

        /// <summary>Highest site height a wave keeps (1,024).</summary>
        public int MaxHeight => Value(7);

        /// <summary>Turns before a rebirth at which the rebirth wave starts, when the tribe has people but no shaman (in the
        /// original: 5).</summary>
        public int RebirthWaveTurns => Value(8);

        /// <summary>Turns a pillar takes to rise (view).</summary>
        public int PillarRiseTurns => Value(9);

        /// <summary>Turns a pillar takes to sink (view).</summary>
        public int PillarSinkTurns => Value(10);

        /// <summary>World units under the ground a pillar rises from and sinks to (in the original: 256).</summary>
        public int PillarDepth => Value(11);

        /// <summary>A removed site's pillars sink one every this many turns (the original effect 77).</summary>
        public int PillarSinkEvery => Value(12);

        /// <summary>The moving shaman stops within this many units of the new centre on both axes (in the original:
        /// 120).</summary>
        public int MoveReachUnits => Value(13);

        /// <summary>Turns she levitates there before the wave (anim 0x5d, 12).</summary>
        public int MovePoseTurns => Value(14);

        /// <summary>Turns she waits at least for the wave before the swap (10; then until it ends).</summary>
        public int MoveWaveMinTurns => Value(15);

        /// <summary>Turns between two of the move's shots (in the original: one on every other turn, 2).</summary>
        public int MoveShotTurns => Value(16);

        /// <summary>
        /// A new pillar's lean, in angle steps.
        /// </summary>
        public int PillarTilt => Value(17);

        /// <summary>A rising pillar straightens by this many steps a turn (in the original: 32, upright after 8
        /// turns).</summary>
        public int PillarRiseTiltStep => Value(18);

        /// <summary>A sinking pillar leans by this many steps a turn up to <see cref="PillarTilt"/> (in the original:
        /// 16).</summary>
        public int PillarSinkTiltStep => Value(19);

        /// <summary>Projectile id of the move's shots (<c>moveShot</c>).</summary>
        public string MoveShot { get; }

        /// <summary>Effect id where a move's shot lands (<c>pillarLanding</c>): it puts the slot's new pillar up.</summary>
        public string PillarLanding { get; }

        /// <summary>Scenery id of the pillars (<c>pillarScenery</c>).</summary>
        public string PillarScenery { get; }

        /// <summary>Effect id of a moved site's wave.</summary>
        public string MoveWave { get; }

        /// <summary>Effect id of the wave before a rebirth.</summary>
        public string RebirthWave { get; }

        /// <summary>Pillar offsets from the centre, in cells.</summary>
        public IReadOnlyList<CellCoord> Pillars => _pillars;

        /// <summary>Same values and pillars.</summary>
        public bool SameAs(ReincarnationRules other)
        {
            if (!Equals(other) || other._pillars.Length != _pillars.Length || !string.Equals(MoveWave, other.MoveWave, StringComparison.Ordinal)
                || !string.Equals(RebirthWave, other.RebirthWave, StringComparison.Ordinal)
                || !string.Equals(PillarScenery, other.PillarScenery, StringComparison.Ordinal)
                || !string.Equals(MoveShot, other.MoveShot, StringComparison.Ordinal)
                || !string.Equals(PillarLanding, other.PillarLanding, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < _pillars.Length; i++)
            {
                if (_pillars[i] != other._pillars[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
