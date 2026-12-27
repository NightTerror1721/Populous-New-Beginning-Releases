using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.faces</c> section: how the faces broken off buildings fly (the move class of internal things). Speeds are
    /// world units a movement pass, as the original's.
    /// </summary>
    public sealed class FaceRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames =
        {
            "gravity", "maxSpeed", "maxVertical", "maxPushVertical", "landFriction", "seaFriction", "airDrag", "minBounce",
            "speedMin", "speedRange", "upMin", "upRange", "spinMin", "spinRange",
            "slowSpeed", "slowUpMin", "slowUpRange", "slowBounce", "slowYawMask", "slowPitchMask", "slowRollMask",
        };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public FaceRules(IReadOnlyList<int> values)
            : base("economy.faces", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static FaceRules Original { get; } = new FaceRules(new[]
        {
            32, 192, 2048, 512, 28, 72, 2, 32,
            0x40, 256, 0x80, 128, 0x16, 0xaa,
            0x20, 0x40, 0x20, 0x18, 0x15, 0xa9, 0x15,
        });

        /// <summary>Gravity a movement pass.</summary>
        public int Gravity => Value(0);

        /// <summary>Fastest along the ground, per axis.</summary>
        public int MaxSpeed => Value(1);

        /// <summary>Fastest up or down after a pass.</summary>
        public int MaxVertical => Value(2);

        /// <summary>Fastest up or down before a thrown face's first pass.</summary>
        public int MaxPushVertical => Value(3);

        /// <summary>Friction along the ground of a thrown face on land.</summary>
        public int LandFriction => Value(4);

        /// <summary>Friction along the ground of a thrown face at sea.</summary>
        public int SeaFriction => Value(5);

        /// <summary>Drag along the ground of a face in the air, a pass.</summary>
        public int AirDrag => Value(6);

        /// <summary>A bounce speed at or above this may bounce again.</summary>
        public int MinBounce => Value(7);

        /// <summary>Slowest push along the ground of a face (in the original: 64 + rand % 256).</summary>
        public int SpeedMin => Value(8);

        /// <summary>Random part of that push.</summary>
        public int SpeedRange => Value(9);

        /// <summary>Slowest upward speed, also its bounce speed (in the original: 128 + rand % 128).</summary>
        public int UpMin => Value(10);

        /// <summary>Random part of that speed.</summary>
        public int UpRange => Value(11);

        /// <summary>Slowest spin a turn on each axis (in the original: 22 + rand % 170).</summary>
        public int SpinMin => Value(12);

        /// <summary>Random part of that spin.</summary>
        public int SpinRange => Value(13);

        /// <summary>The damage meter's slow faces: their push along the ground.</summary>
        public int SlowSpeed => Value(14);

        /// <summary>Slowest upward speed of a slow face (64 + rand % 32).</summary>
        public int SlowUpMin => Value(15);

        /// <summary>Random part of that speed.</summary>
        public int SlowUpRange => Value(16);

        /// <summary>Bounce speed of a slow face.</summary>
        public int SlowBounce => Value(17);

        /// <summary>A slow face's yaw spin: a random number masked with this.</summary>
        public int SlowYawMask => Value(18);

        /// <summary>A slow face's pitch spin mask.</summary>
        public int SlowPitchMask => Value(19);

        /// <summary>A slow face's roll spin mask.</summary>
        public int SlowRollMask => Value(20);
    }
}
