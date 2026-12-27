using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    public sealed class GroundRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames =
        {
            "sinkShare32", "collapseTurns", "waterGraceTurns", "checkEveryTurns", "tiltRate", "tiltMax", "wreckTurns", "wreckTiltTurn", "wreckSlideTilt",
            "wreckSlideAccel", "wreckSlideMax", "wreckSinkStart", "wreckSinkAccel", "wreckSinkEvery", "wreckSinkMax", "wreckWobbleUp",
            "wreckWobbleDown", "wreckWobbleMax", "channelCheckEvery", "channelLength",
        };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public GroundRules(IReadOnlyList<int> values)
            : base("economy.ground", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static GroundRules Original { get; } = new GroundRules(new[] { 20, 2, 8, 4, 8, 0x271, 80, 5, 0x38, 2, 26, 1, 2, 8, 20, 2, 6, 0x38, 32, 6 });

        /// <summary>A building sinks when more than this many 32nds of its level points are under water.</summary>
        public int SinkShare32 => Value(0);

        /// <summary>
        /// Turns a collapsing building stands before it is removed (state 3: its entry).
        /// </summary>
        public int CollapseTurns => Value(1);

        /// <summary>
        /// Checks the settle leaves the points at sea level alone after the count of points under water changed (down to 1):
        /// the ground keeps sinking under the building instead of being lifted back at once.
        /// </summary>
        public int WaterGraceTurns => Value(2);

        /// <summary>
        /// An uneven building checks its ground once in this many of its turns; one that cannot sink (the vault, the prison)
        /// every turn.
        /// </summary>
        public int CheckEveryTurns => Value(3);

        /// <summary>
        /// Steps a turn a sinking thing tips by toward its tilt heading (in the original: pitch and roll ± 2 × 8 or ± 8 by the
        /// heading's octant), the sinking wreck's and sinking scenery's.
        /// </summary>
        public int TiltRate => Value(4);

        /// <summary>How far it tips at most, in steps either way (in the original: clamped to 0x271 … 0x58e =
        /// −0x271).</summary>
        public int TiltMax => Value(5);

        /// <summary>Turns the sinking wreck of a building lasts (internal 19).</summary>
        public int WreckTurns => Value(6);

        /// <summary>Steps a turn the wreck's tilt heading turns toward the side with the most water.</summary>
        public int WreckTiltTurn => Value(7);

        /// <summary>Tipped more than this (pitch or roll) it starts to slide toward the water (in the original:
        /// 0x38).</summary>
        public int WreckSlideTilt => Value(8);

        /// <summary>The slide speeds up by this a turn.</summary>
        public int WreckSlideAccel => Value(9);

        /// <summary>Its slide speed at most, units a turn (0x1a).</summary>
        public int WreckSlideMax => Value(10);

        /// <summary>Its sinking speed at the start, height units a turn.</summary>
        public int WreckSinkStart => Value(11);

        /// <summary>The sinking speeds up by this every <see cref="WreckSinkEvery"/> turns.</summary>
        public int WreckSinkAccel => Value(12);

        /// <summary>Turns between two speed-ups of the sinking (8).</summary>
        public int WreckSinkEvery => Value(13);

        /// <summary>Its sinking speed at most (0x14).</summary>
        public int WreckSinkMax => Value(14);

        /// <summary>The wobble's rate grows by this a turn while it turns toward its tilt heading.</summary>
        public int WreckWobbleUp => Value(15);

        /// <summary>… and falls by this a turn while it turns away; at 0 it turns back.</summary>
        public int WreckWobbleDown => Value(16);

        /// <summary>The wobble's rate at most, steps a turn (0x38).</summary>
        public int WreckWobbleMax => Value(17);

        /// <summary>
        /// A coastal building still settling checks its water channel once in this many of its turns; it also checks once the
        /// ground is even again.
        /// </summary>
        public int ChannelCheckEvery => Value(18);

        /// <summary>Points the water channel runs out from each sea-level point (in the original: 6).</summary>
        public int ChannelLength => Value(19);
    }
}
