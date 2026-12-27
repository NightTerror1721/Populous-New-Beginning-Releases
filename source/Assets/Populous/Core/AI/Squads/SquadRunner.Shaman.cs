using Populous.AI.Operations;
using Populous.AI.Ports;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Squads
{
    /// <summary>A wave and the shaman that goes with it (<see cref="Squad.WithShaman"/>): it leaves with her and lets her empty her charges first.</summary>
    public sealed partial class SquadRunner
    {
        /// <summary>A wave without an opener stops this far from its target, in cells, while she empties her charges.</summary>
        public const int UnloadHoldCells = 14;

        /// <summary>A gathered wave waits for the shaman on her way to it at most this long since it was made (60 s).</summary>
        public const int HerWaitTicks = 2880;

        /// <summary>She is with a gathering wave this near its rally point, in cells.</summary>
        public const int HerRallyCells = 8;

        // The shaman is on her way to this wave's rally point (a FollowArmy task of the Shaman manager) and not there yet.
        private static bool WaitsForHer(in Squad squad, in AiContext context)
        {
            if (!squad.WithShaman || context.Tick - squad.Since >= context.Clock.Ticks(HerWaitTicks))
            {
                return false;
            }

            EntityId shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            AiTaskId holder = shaman.IsNone ? AiTaskId.None : context.Claims.OwnerOf(shaman).Task;
            if (holder.IsNone || !context.Tasks.IsLive(holder) || !TaskUnits.TryPosition(context.View, shaman, out WorldCoord at))
            {
                return false;
            }

            ref AiTask walk = ref context.Tasks.Get(holder);
            return walk.Kind == AiTaskKind.FollowArmy && walk.TargetPoint == squad.Rally
                && !context.View.Map.Metrics.IsWithinUnits(at, squad.Rally, HerRallyCells * MapMetrics.UnitsPerCell);
        }

        // Ashore: the shaman who crossed with the wave is free again (Spells casts with her, the Shaman manager keeps her with it). When she
        // is not there the wave does not wait for her: no opener, no emptying.
        private int LetHerGo(ref Squad squad, in AiContext context, int count)
        {
            EntityId shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                if (_units[i] == shaman)
                {
                    context.Claims.Release(shaman);
                    continue;
                }

                _units[left++] = _units[i];
            }

            if (left == count && squad.WithShaman && !(TaskUnits.TryPosition(context.View, shaman, out WorldCoord at) && CanWalk(context, at, squad.Centre)))
            {
                squad.WithShaman = false;
                squad.HasOpener = false;
            }

            return left;
        }

        // A marching wave with no opener planned, near its target, whose shaman holds big charges: it stops once for her.
        private static bool StopsForHer(in Squad squad, in AiContext context, WorldCoord centre) =>
            squad.WithShaman && !squad.HasOpener && !squad.OpenerDone
            && context.View.Map.Metrics.IsWithinUnits(centre, squad.Target, UnloadHoldCells * MapMetrics.UnitsPerCell)
            && context.Ai.Ports.Spells is ISpellPlanner spells && spells.Unloads(context, in squad);

        // The hold ends once the opener is over (when there is one) and the shaman has emptied her charges or taken too long:
        // Spells puts HoldUntil off cast after cast.
        private static bool HoldOver(ref Squad squad, in AiContext context)
        {
            if (squad.HasOpener && !OpenerOver(ref squad, context))
            {
                return false;
            }

            if (squad.HoldUntil < squad.Since && context.Ai.Ports.Spells is ISpellPlanner spells && spells.Unloads(context, in squad))
            {
                squad.HoldUntil = context.Tick + context.Clock.Ticks(SpellsModule.UnloadGraceTicks); // the opener is over: now the rest
            }

            return context.Tick >= squad.HoldUntil;
        }
    }
}
