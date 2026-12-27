using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Every key is optional in the file; a missing one keeps the original's value.
    /// </summary>
    public sealed class PreachRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "preachTurns", "openBookTurns", "captureEveryTurns", "captureSize", "captureSizeInside", "fewListeners", "gestureEveryTurns",
            "gestureOneTurns", "gestureTwoTurns", "fidgetTurns", "fidgetTurnEveryTurns", "fidgetTurnStep", "instantAloneTurns",
            "convertTurns", "convertChance", "spawnRadiusUnits", "spawnHeadings", "seatRings", "seatRingUnits",
            "seatReachUnits", "sitEveryTurns", "sitTurns", "woodPile", "autoPreachCells",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public PreachRules(IReadOnlyList<int> values)
            : base("behaviour.preach", KeyNames, values)
        {
            if (PreachTurns < 1 || CaptureEveryTurns < 1 || CaptureSize < 1 || GestureEveryTurns < 1 || FidgetTurnEveryTurns < 1
                || ConvertChance < 1 || SpawnHeadings < 1 || SitEveryTurns < 1 || WoodPile < 1)
            {
                throw new System.ArgumentException(
                    "behaviour.preach: preachTurns, captureEveryTurns, captureSize, gestureEveryTurns, fidgetTurnEveryTurns, convertChance, spawnHeadings, sitEveryTurns and woodPile ≥ 1");
            }

            if (SeatRings > 8)
            {
                throw new System.ArgumentException("behaviour.preach: seatRings ≤ 8");
            }
        }

        /// <summary>The original's numbers.</summary>
        public static PreachRules Original { get; } = new PreachRules(new[]
        {
            840, 10, 2, 3, 2, 5, 16, 10, 18, 40, 8, 24, 32, 200, 3, 1280, 64, 3, 256, 111, 16, 7, 100, 1,
        });

        /// <summary>Turns a sermon lasts before the book is opened again or the next order starts (0x348 = 840).</summary>
        public int PreachTurns => Value(0);

        /// <summary>Turns the preacher opens its book (clip <c>book-out</c>: (4 + 1) frames × 2 turns).</summary>
        public int OpenBookTurns => Value(1);

        /// <summary>Every this many turns the sermon takes in listeners (2).</summary>
        public int CaptureEveryTurns => Value(2);

        /// <summary>Side of the square of cells around the preacher whose people listen (<c>RELIGIOUS_PREACH_DIAM</c> 3).</summary>
        public int CaptureSize => Value(3);

        /// <summary>Added to the side when the preacher preaches from a building (2: 5 × 5 cells).</summary>
        public int CaptureSizeInside => Value(4);

        /// <summary>Under this many listeners the preacher faces the first one and does not fidget (5).</summary>
        public int FewListeners => Value(5);

        /// <summary>Every this many turns the preacher may gesture (half the time) and, with many listeners, fidget (16).</summary>
        public int GestureEveryTurns => Value(6);

        /// <summary>Length of the first gesture (clip <c>preach-one</c>, 10 frames).</summary>
        public int GestureOneTurns => Value(7);

        /// <summary>Length of the second gesture (clip <c>preach-two</c>, 18 frames).</summary>
        public int GestureTwoTurns => Value(8);

        /// <summary>Turns of a slow turn while fidgeting (0x28 = 40).</summary>
        public int FidgetTurns => Value(9);

        /// <summary>A slow turn steps every this many turns (8).</summary>
        public int FidgetTurnEveryTurns => Value(10);

        /// <summary>Heading step of a slow turn, of 2,048 (0x18 = 24).</summary>
        public int FidgetTurnStep => Value(11);

        /// <summary>An instant (automatic) sermon ends after this many turns with nobody listening (32).</summary>
        public int InstantAloneTurns => Value(12);

        /// <summary>A listener rolls for conversion every this many turns, ± an eighth (<c>PREACHEE_CONV_FREQ</c> 200).</summary>
        public int ConvertTurns => Value(13);

        /// <summary>One roll in this many converts (<c>PREACHEE_CONV_CHANCE</c> 3).</summary>
        public int ConvertChance => Value(14);

        /// <summary>The converted walk to a point this far from the preacher (0x500 = 1,280 world units).</summary>
        public int SpawnRadiusUnits => Value(15);

        /// <summary>Headings that point may take (64).</summary>
        public int SpawnHeadings => Value(16);

        /// <summary>Rings of listener seats around the preacher (3: 8, 16 and 24 seats; <c>MAX_NUM_PREACH_POSITIONS</c> 48).</summary>
        public int SeatRings => Value(17);

        /// <summary>Radius step of the seat rings, world units (256: rings at 256, 512 and 768).</summary>
        public int SeatRingUnits => Value(18);

        /// <summary>A listener this close to its seat on both axes sits on it (0x6f = 111).</summary>
        public int SeatReachUnits => Value(19);

        /// <summary>Every this many turns a standing listener may sit down (half the time; 16).</summary>
        public int SitEveryTurns => Value(20);

        /// <summary>Turns a listener takes to sit down (its <c>sit</c> clip).</summary>
        public int SitTurns => Value(21);

        /// <summary>Wood a seated listener drops per pile (100).</summary>
        public int WoodPile => Value(22);

        /// <summary>An idle preacher starts an instant sermon when a convertible enemy stands within this many cells (1: 3 × 3).</summary>
        public int AutoPreachCells => Value(23);

        /// <summary>Seats on ring <paramref name="ring"/> (0-based): 8 · (ring + 1).</summary>
        public static int SeatsOnRing(int ring) => 8 * (ring + 1);

        /// <summary>All the seats: 8 + 16 + 24 … for <see cref="SeatRings"/> rings.</summary>
        public int SeatCount => 4 * SeatRings * (SeatRings + 1);
    }
}
