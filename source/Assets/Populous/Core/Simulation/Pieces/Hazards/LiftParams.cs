using System;
using Populous.Core.Identity;
using Populous.Simulation.Effects;
using Populous.Simulation.Hazards;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// The parameters of a <see cref="SpiralLift"/> that every lifting piece takes after its own (their defaults are the
    /// whirlwind's).
    /// </summary>
    internal static class LiftParams
    {
        /// <summary>How many parameters <see cref="With"/> appends.</summary>
        internal const int Count = 11;

        /// <summary><paramref name="own"/> followed by the spiral and throw parameters.</summary>
        internal static PieceParam[] With(params PieceParam[] own)
        {
            var all = new PieceParam[own.Length + Count];
            Array.Copy(own, all, own.Length);
            int i = own.Length;
            all[i++] = PieceParam.Int("spiralTurns", 0x13, 0, 4096);
            all[i++] = PieceParam.Int("spiralAngleStep", 0x143, 0, 2047);
            all[i++] = PieceParam.Int("spiralRise", 0x4bca, 0, 1 << 20);
            all[i++] = PieceParam.Int("spiralRadiusScale", 0xff, 0, 1 << 16);
            all[i++] = PieceParam.Int("spiralRadiusDivisor", 0x5a0, 1, 1 << 16);
            all[i++] = PieceParam.Int("spiralJitter", 0x4bca, 0, 1 << 20);
            all[i++] = PieceParam.Int("spiralDrop", 0x25, -65536, 65536);
            all[i++] = PieceParam.Int("throwSpeed", 0xc0, 0, 8192);
            all[i++] = PieceParam.Int("throwUp", 0xe6, 0, 8192);
            all[i++] = PieceParam.Int("gravity", 32, 0, 8192);
            all[i] = PieceParam.Int("maxFall", 512, 0, 65536);
            return all;
        }

        /// <summary>The lift whose parameters start at argument <paramref name="first"/>.</summary>
        internal static SpiralLift Read(ref PieceContext c, int first) => new SpiralLift
        {
            Turns = c.Arg(first),
            AngleStep = c.Arg(first + 1),
            Rise = c.Arg(first + 2),
            RadiusScale = c.Arg(first + 3),
            RadiusDivisor = c.Arg(first + 4),
            Jitter = c.Arg(first + 5),
            Drop = c.Arg(first + 6),
            ThrowSpeed = c.Arg(first + 7),
            ThrowUp = c.Arg(first + 8),
            Gravity = c.Arg(first + 9),
            MaxFall = c.Arg(first + 10),
        };

        /// <summary>
        /// The random stream of one carried thing, derived from the carrying effect's stream (not advancing it) and the thing,
        /// so a carry's spiral and throw never draw from the match's shared random.
        /// </summary>
        internal static uint StreamFor(ref PieceContext c, EntityId thing) => EffectRandom.Seed(c.Rng, thing.Raw);
    }
}
