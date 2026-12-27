using Populous.Core.Identity;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// The one way an extension changes the fog of war (plan F13.12): a tribe that ignores the fog (the AI's
    /// <c>seeThroughFog</c> cheat: it knows, attacks and casts as with no fog). Set from inside the tick only.
    /// </summary>
    public interface IFogCheats
    {
        /// <summary>Makes <paramref name="tribe"/> see the whole map (<paramref name="on"/>) or play by the fog again.</summary>
        void SetIgnoresFog(TribeId tribe, bool on);
    }
}
