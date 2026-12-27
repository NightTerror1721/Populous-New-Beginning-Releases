using System;
using System.Collections.Generic;
using Populous.Data.Levels;
using Populous.Data.Pieces;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// What a level's triggers can give (the original's discovery masks, any owner, permanent and one-shot alike). Ours: a
    /// reward piece of the given names in any trigger action, directly or in a <c>give-rewards</c> list, marks the definition
    /// its argument names.
    /// </summary>
    public static class RewardDiscoveries
    {
        private const string RewardsKey = "rewards";
        private const string PieceKey = "piece";
        private const string ArgsKey = "args";

        /// <summary>
        /// Sets <paramref name="into"/>[i] for every definition i that a <paramref name="pieceA"/> or <paramref name="pieceB"/>
        /// reward of <paramref name="triggers"/> names in its <paramref name="argument"/> (<paramref name="indexOf"/>: id → index, −1 unknown).
        /// </summary>
        public static void Mark(IReadOnlyList<LevelTrigger> triggers, string pieceA, string pieceB, string argument, Func<string, int> indexOf,
            Span<bool> into)
        {
            if (indexOf == null)
            {
                throw new ArgumentNullException(nameof(indexOf));
            }

            if (triggers == null)
            {
                return;
            }

            foreach (LevelTrigger trigger in triggers)
            {
                foreach (PieceUse action in trigger.Actions)
                {
                    Visit(action.Piece, action.Args, pieceA, pieceB, argument, indexOf, into);
                    PieceArgs rewards = action.Args?.Get(RewardsKey);
                    if (rewards == null || rewards.Kind != PieceArgsKind.List)
                    {
                        continue;
                    }

                    foreach (PieceArgs reward in rewards.Items)
                    {
                        if (reward != null && reward.Kind == PieceArgsKind.Object)
                        {
                            Visit(reward.Get(PieceKey)?.Text, reward.Get(ArgsKey), pieceA, pieceB, argument, indexOf, into);
                        }
                    }
                }
            }
        }

        private static void Visit(string piece, PieceArgs args, string pieceA, string pieceB, string argument, Func<string, int> indexOf,
            Span<bool> into)
        {
            if (args == null || args.Kind != PieceArgsKind.Object
                || !(string.Equals(piece, pieceA, StringComparison.Ordinal) || string.Equals(piece, pieceB, StringComparison.Ordinal)))
            {
                return;
            }

            string id = args.Get(argument)?.Text;
            int index = id != null ? indexOf(id) : -1;
            if ((uint)index < (uint)into.Length)
            {
                into[index] = true;
            }
        }
    }
}
