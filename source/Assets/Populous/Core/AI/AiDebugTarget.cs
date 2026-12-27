using System;
using Populous.AI.Tactics;
using Populous.Core.Spatial;
using Populous.Data.AI;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;

namespace Populous.AI
{
    /// <summary>
    /// The AI's target of the <c>debug.extension</c> cheat (first-release plan, PR A): the developer console's <c>ai.goal</c>,
    /// <c>ai.tactic</c>, <c>ai.character</c>, <c>ai.centre</c> and <c>ai.enable</c> change the AI inside the tick, through a
    /// recorded command, instead of touching it from the frame.
    /// </summary>
    public sealed class AiDebugTarget : IExtensionDebugTarget
    {
        /// <summary>The id it is registered as.</summary>
        public const ushort Id = 1;

        private readonly AiSystem _ai;
        private readonly AiCharacterCatalog _characters;

        /// <summary>A target over <paramref name="ai"/>; <paramref name="characters"/> is what <see cref="AiDebugOp.SetCharacter"/> indexes.</summary>
        public AiDebugTarget(AiSystem ai, AiCharacterCatalog characters)
        {
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            _characters = characters ?? AiCharacterCatalog.Empty;
        }

        /// <inheritdoc />
        public CommandRejectReason Validate(in DebugExtensionCommand command, long tick)
        {
            if (command.Tribe.IsNeutral)
            {
                return CommandRejectReason.WrongTarget;
            }

            TribeAi ai = _ai.For(command.Tribe);
            if (ai == null)
            {
                return CommandRejectReason.WrongTarget;
            }

            bool valid;
            switch ((AiDebugOp)command.Op)
            {
                case AiDebugOp.PushGoal:
                    valid = command.Arg0 >= 0 && command.Arg0 <= byte.MaxValue && Enum.IsDefined(typeof(AiGoal), (byte)command.Arg0)
                        && command.Arg1 >= 0 && command.Arg1 <= int.MaxValue; // seconds × ticks/s cannot overflow the tick
                    break;
                case AiDebugOp.AutoGoals:
                case AiDebugOp.ReleaseCentre:
                    valid = true;
                    break;
                case AiDebugOp.RunTactic:
                    if (!(ai.Module(AiModuleId.Tactics) is TacticsModule))
                    {
                        return CommandRejectReason.NotAllowed;
                    }

                    valid = command.Arg0 >= 1 && command.Arg0 < TacticLibrary.Count;
                    break;
                case AiDebugOp.SetCharacter:
                    valid = command.Arg0 >= 0 && command.Arg0 < _characters.Count;
                    break;
                case AiDebugOp.FixCentre:
                    int cells = ai.Context().View.Map.Metrics.CellsPerSide; // a cell of the map
                    valid = command.Arg0 >= 0 && command.Arg1 >= 0 && command.Arg0 < cells && command.Arg1 < cells;
                    break;
                case AiDebugOp.Enable:
                    valid = command.Arg1 >= 0 && command.Arg1 <= ushort.MaxValue;
                    break;
                default:
                    valid = false;
                    break;
            }

            if (!valid)
            {
                return CommandRejectReason.InvalidArguments;
            }

            return CommandRejectReason.None;
        }

        /// <inheritdoc />
        public void Apply(in DebugExtensionCommand command, long tick)
        {
            TribeAi ai = _ai.For(command.Tribe);
            switch ((AiDebugOp)command.Op)
            {
                case AiDebugOp.PushGoal:
                    long until = 0;
                    if (command.Arg1 > 0)
                    {
                        until = tick + (command.Arg1 * ai.Context().View.Rate.TicksPerSecond);
                    }

                    ai.Strategy = StrategyMode.Guided;
                    ai.StrategyState.PushGoal((AiGoal)command.Arg0, until);
                    break;
                case AiDebugOp.AutoGoals:
                    ai.StrategyState.ClearPushedGoals();
                    ai.Strategy = StrategyMode.Auto;
                    break;
                case AiDebugOp.RunTactic:
                    ((TacticsModule)ai.Module(AiModuleId.Tactics)).Run((TacticId)command.Arg0, ai.Context());
                    break;
                case AiDebugOp.SetCharacter:
                    ai.SetCharacter(_characters[(int)command.Arg0]);
                    break;
                case AiDebugOp.FixCentre:
                    ai.Base.FixCentre(WorldCoord.FromUnits(
                        ((int)command.Arg0 * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                        ((int)command.Arg1 * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2)));
                    break;
                case AiDebugOp.ReleaseCentre:
                    ai.Base.ReleaseCentre();
                    break;
                case AiDebugOp.Enable:
                    if (command.Arg1 == 0)
                    {
                        ai.Enabled = command.Arg0 != 0;
                    }
                    else
                    {
                        ai.SetModuleEnabled(new AiModuleId((ushort)command.Arg1), command.Arg0 != 0);
                    }

                    break;
            }
        }
    }
}
