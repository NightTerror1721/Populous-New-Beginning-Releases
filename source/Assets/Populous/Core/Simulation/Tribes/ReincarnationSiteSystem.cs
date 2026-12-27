using System;
using Populous.Core.Identity;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// <c>tribes.sites</c> (plan F9.15, F9.15b), once per turn after <c>tribes.economy</c>: a tribe with nobody left (no person at
    /// all, shaman included) loses its site; a site forgets its wave once the wave effect has ended; the pillars rise, follow the ground and sink.
    /// Giving up (<c>GIVE_UP_AND_SULK</c>, F16) never removes a site: like the original it only cancels the shaman's
    /// pending reincarnation, and the site goes later by this rule.
    /// </summary>
    public sealed class ReincarnationSiteSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "tribes.sites";

        private readonly World _world;

        /// <summary>The site system of <paramref name="world"/>.</summary>
        public ReincarnationSiteSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick % _world.ActivityTicksPerTurn) != 0)
            {
                return;
            }

            ReincarnationSites sites = _world.Sites;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (!sites[tribe].Active)
                {
                    continue;
                }

                if (_world.Tribes[tribe].People == 0)
                {
                    sites.Remove(tribe);
                    continue;
                }

                sites.ForgetEndedWave(tribe);
            }

            sites.Pillars.Advance(context.Tick);
        }
    }
}
