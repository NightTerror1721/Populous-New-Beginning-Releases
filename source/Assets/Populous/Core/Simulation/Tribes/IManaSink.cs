using Populous.Core.Identity;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// What draws on a tribe's mana update before and after its spells: the training buildings.
    /// <see cref="Spells.SpellCharging"/> calls it in this order: <see cref="Release"/>, <see cref="Share"/>, the spells, then
    /// <see cref="TakeLeft"/> with what the spells did not take.
    /// </summary>
    public interface IManaSink
    {
        /// <summary>Mana given back this update (buildings that stopped training); it joins the update.</summary>
        int Release(TribeId tribe);

        /// <summary>The share taken from the update <paramref name="pool"/> before the spells; returns what was taken.</summary>
        int Share(TribeId tribe, int pool);

        /// <summary>Mana the tribe's sinks hold now (in the original: every training building's).</summary>
        long Held(TribeId tribe);

        /// <summary>Takes up to <paramref name="amount"/> back out of what they hold, evenly; returns what was taken.</summary>
        int Drain(TribeId tribe, int amount);

        /// <summary>Takes from what the spells left (<paramref name="left"/>); returns what was taken.</summary>
        int TakeLeft(TribeId tribe, int left);
    }
}
