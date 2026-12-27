using Populous.Core.Identity;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Tells which things something carries in the air (a whirlwind's people): the selector counts them as airborne however low
    /// they are.
    /// </summary>
    public interface ICarryQuery
    {
        /// <summary>True when <paramref name="thing"/> is carried.</summary>
        bool IsCarried(EntityId thing);

        /// <summary>Things carried now (some may be carried twice).</summary>
        int CarriedCount { get; }

        /// <summary>The <paramref name="index"/>-th carried thing, 0 … <see cref="CarriedCount"/> − 1 (the people view, plan F18.1 P6).</summary>
        EntityId CarriedAt(int index);
    }
}
