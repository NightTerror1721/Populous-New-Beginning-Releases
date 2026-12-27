using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// What an order does to each of its units (<see cref="OrderSubjects.ForEach{TVisitor}"/>). A struct visitor, so the
    /// walk neither allocates nor calls through a delegate.
    /// </summary>
    public interface IOrderUnitVisitor
    {
        /// <summary>Called once per unit of the order's subject.</summary>
        void Visit(EntityId id, ref UnitData unit);
    }
}
