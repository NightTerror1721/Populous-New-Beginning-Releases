using Populous.Core.Identity;
using Populous.Data.Levels;
using Populous.Simulation.Commands;

namespace Populous.Input.Players
{
    /// <summary>The seat on this machine and the tribe it controls (plan F6, D14): every command it sends carries that tribe.</summary>
    public sealed class LocalPlayer
    {
        /// <summary>A player for <paramref name="tribe"/> (1 … <see cref="TribeId.MaxTribes"/>).</summary>
        public LocalPlayer(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                throw new System.ArgumentException("the local player controls a playable tribe", nameof(tribe));
            }

            Tribe = tribe;
            Origin = new CommandOrigin(tribe, CommandSource.Human);
        }

        /// <summary>The tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>Where its commands come from: the tribe, a human.</summary>
        public CommandOrigin Origin { get; }

        /// <summary>The level's first human tribe, else its first playable tribe, else tribe 1 (no level, or no tribes).</summary>
        public static LocalPlayer ForLevel(LevelDefinition level)
        {
            if (level != null)
            {
                TribeId fallback = TribeId.Neutral;
                for (int i = 0; i < level.Tribes.Count; i++)
                {
                    LevelTribe tribe = level.Tribes[i];
                    if (tribe.Id.IsNeutral)
                    {
                        continue;
                    }

                    if (tribe.Control == TribeControl.Human)
                    {
                        return new LocalPlayer(tribe.Id);
                    }

                    if (fallback.IsNeutral)
                    {
                        fallback = tribe.Id;
                    }
                }

                if (!fallback.IsNeutral)
                {
                    return new LocalPlayer(fallback);
                }
            }

            return new LocalPlayer(TribeId.FromRaw(1));
        }
    }
}
