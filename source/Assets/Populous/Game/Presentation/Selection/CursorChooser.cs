using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// Chooses the game pointer's look like the original (research SelectionAndOrders §10). The arrow carries the next order's
    /// number while orders are chained. No allocation; no engine types.
    /// </summary>
    public static class CursorChooser
    {
        /// <summary>The highest slot shown (arrow "8"): the queue holds 8 orders.</summary>
        public const int MaxQueueSlot = 7;

        /// <summary>The look for <paramref name="target"/> with this selection.</summary>
        /// <param name="selected">The local player's selected people.</param>
        /// <param name="carriers">Those of them that can carry wood (braves; <c>woodCarry</c> &gt; 0).</param>
        /// <param name="queued">The most orders any of them holds (current one included).</param>
        /// <param name="chaining">Ctrl is held: the next order is queued.</param>
        /// <param name="target">What is under the pointer.</param>
        /// <param name="shamans">Those of them that are shamans (the only ones who worship at a shaman-only site).</param>
        public static CursorState Choose(int selected, int carriers, int queued, bool chaining, CursorTarget target, int shamans = 0)
        {
            if (selected <= 0)
            {
                return new CursorState(0, CursorOrderIcon.None, false);
            }

            int slot = chaining ? System.Math.Max(0, System.Math.Min(queued, MaxQueueSlot)) : 0;
            switch (target)
            {
                case CursorTarget.Ground:
                    return new CursorState(slot, CursorOrderIcon.Move, false);
                case CursorTarget.Water:
                    return new CursorState(slot, CursorOrderIcon.Move, true);
                case CursorTarget.Tree:
                    return new CursorState(slot, carriers > 0 ? CursorOrderIcon.GatherTree : CursorOrderIcon.Move, false);
                case CursorTarget.Pile:
                    return new CursorState(slot, carriers > 0 ? CursorOrderIcon.GatherPile : CursorOrderIcon.Move, false);
                case CursorTarget.Site:
                    // Others fall through to the move.
                    return new CursorState(slot, carriers > 0 ? CursorOrderIcon.Build : CursorOrderIcon.Move, false);
                case CursorTarget.Dismantle:
                    // Others fall through to the move.
                    return new CursorState(slot, carriers > 0 ? CursorOrderIcon.Dismantle : CursorOrderIcon.Move, false);
                case CursorTarget.Enterable:
                case CursorTarget.Full:
                    // The people wait at the door.
                    return new CursorState(slot, CursorOrderIcon.Enter, false);
                case CursorTarget.WorshipSite:
                    return new CursorState(slot, CursorOrderIcon.Worship, false);
                case CursorTarget.ShamanSite:
                    // Only shamans worship there (Krampus: obelisks too); others fall through to the move.
                    return new CursorState(slot, shamans > 0 ? CursorOrderIcon.Worship : CursorOrderIcon.Move, false);
                case CursorTarget.Enemy:
                    return new CursorState(slot, CursorOrderIcon.Attack, false);
                case CursorTarget.Boat:
                case CursorTarget.BoatRefused:
                    return new CursorState(slot, CursorOrderIcon.BoardBoat, target == CursorTarget.BoatRefused);
                case CursorTarget.Balloon:
                case CursorTarget.BalloonRefused:
                    return new CursorState(slot, CursorOrderIcon.BoardBalloon, target == CursorTarget.BalloonRefused);
                case CursorTarget.GuardPost:
                case CursorTarget.GuardPostRefused:
                    // Without VALID_GUARD_POST_POS the "no" sign.
                    return new CursorState(slot, CursorOrderIcon.Guard, target == CursorTarget.GuardPostRefused);
                default:
                    // People (follow, preach: F11) and nothing: the arrow and the count only.
                    return new CursorState(slot, CursorOrderIcon.None, false);
            }
        }

        /// <summary>
        /// Frame <paramref name="step"/> of an animation of <paramref name="frames"/>: a loop, or with
        /// <paramref name="pingPong"/> 0, 1 … n−1, n−2 … 1, 0, 1 ….
        /// </summary>
        public static int Frame(long step, int frames, bool pingPong)
        {
            if (frames <= 1 || step < 0)
            {
                return 0;
            }

            if (!pingPong)
            {
                return (int)(step % frames);
            }

            int period = (2 * frames) - 2;
            int at = (int)(step % period);
            return at < frames ? at : period - at;
        }

        /// <summary>
        /// The facts of <paramref name="tribe"/>'s selection the pointer needs: the selected count, how many can carry wood
        /// and the most orders one of them holds.
        /// </summary>
        public static int ReadSelection(IWorldView world, TribeId tribe, out int carriers, out int queued) =>
            ReadSelection(world, tribe, out carriers, out queued, out _);

        /// <summary>The facts of the selection, with how many of them are shamans.</summary>
        public static int ReadSelection(IWorldView world, TribeId tribe, out int carriers, out int queued, out int shamans) =>
            ReadSelection(world, tribe, out carriers, out queued, out shamans, out _);

        /// <summary>
        /// The facts of the selection, with how many ride a vehicle (<paramref name="riders"/>: a boat sails and a balloon flies
        /// there, so a move onto water is theirs to make).
        /// </summary>
        public static int ReadSelection(IWorldView world, TribeId tribe, out int carriers, out int queued, out int shamans, out int riders)
        {
            riders = 0;
            carriers = 0;
            queued = 0;
            shamans = 0;
            if (world == null || tribe.IsNeutral)
            {
                return 0;
            }

            int selected = 0;
            EntityPoolView<UnitData> units = world.Entities.Units;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.Read(slot);
                if (!unit.Selected || unit.Owner != tribe)
                {
                    continue;
                }

                selected++;
                riders += unit.InVehicle ? 1 : 0;
                carriers += world.Definitions.Unit(unit.Definition).WoodCarry > 0 ? 1 : 0;
                shamans += world.Definitions.Unit(unit.Definition).Role == Populous.Data.Definitions.UnitRole.Shaman ? 1 : 0;
                queued = System.Math.Max(queued, world.OrderQueues.Count(slot));
            }

            return selected;
        }
    }
}
