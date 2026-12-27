using Populous.Core.Identity;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Port (finding E): asked by <see cref="MoverPush"/> whether a person knocked off its feet keeps its activity when it gets
    /// control back (in the original: the blasts set it for state 26 RUN_AWAY; the angel's throw for state 40). Movement does
    /// not know the activities: the behaviours implement it.
    /// </summary>
    public interface IKnockDownPolicy
    {
        /// <summary>True when <paramref name="unit"/>, knocked down now, keeps its activity once it stands again.</summary>
        bool KeepsActivity(EntityId unit);
    }
}
