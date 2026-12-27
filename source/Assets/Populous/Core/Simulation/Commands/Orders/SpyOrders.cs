using System;
using Populous.Core.Identity;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The spies' orders out of the ordinary ones (which reads the mask of the selected types): when every unit of the order is
    /// a spy (<see cref="Disguise.CanDisguise"/>), gathering wood becomes a burn order (command 13 instead of 7) and attacking
    /// a building becomes a sabotage (command 15 instead of 19).
    /// </summary>
    internal static class SpyOrders
    {
        /// <summary>True when the order reaches at least one unit and every one is a spy.</summary>
        public static bool AllSpies(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed)
        {
            var check = new SpyCheck(world);
            OrderSubjects.ForEach(world, tribe, subject, listed, ref check);
            return check.Spies > 0 && check.Others == 0;
        }

        private struct SpyCheck : IOrderUnitVisitor
        {
            private readonly World _world;

            public SpyCheck(World world)
            {
                _world = world;
                Spies = 0;
                Others = 0;
            }

            public int Spies;

            public int Others;

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (Disguise.CanDisguise(_world, in unit))
                {
                    Spies++;
                }
                else
                {
                    Others++;
                }
            }
        }
    }
}
