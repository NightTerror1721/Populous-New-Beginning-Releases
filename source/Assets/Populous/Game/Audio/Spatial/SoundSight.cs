using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Visibility;

namespace Populous.Audio.Spatial
{
    /// <summary>
    /// What the fog of war lets the viewer hear (plan F13.12 PR D, D11): its own and its partners' things everywhere, the rest
    /// only on cells it is shown. Everything without fog, without a match and for a viewer that sees all (neutral).
    /// </summary>
    public sealed class SoundSight
    {
        /// <summary>The match listened to; null = none.</summary>
        public IWorldView World { get; set; }

        /// <summary>The tribe whose fog is on screen; neutral = all is seen.</summary>
        public TribeId Viewer { get; set; }

        /// <summary>True when a sound of <paramref name="tribe"/> made by <paramref name="source"/> at <paramref name="at"/> is heard.</summary>
        public bool Hears(TribeId tribe, EntityId source, WorldCoord at)
        {
            IWorldView world = World;
            if (world == null || Viewer.IsNeutral)
            {
                return true;
            }

            return world.Visibility.ShowsOf(Viewer, tribe.IsNeutral ? world.Entities.OwnerOf(source) : tribe, at);
        }

        /// <summary>
        /// True when a sound of <paramref name="tribe"/> that has lost its place (a spell whose shaman is gone) is heard: with
        /// fog only the viewer's and its sight partners', as no cell says whether it is in sight.
        /// </summary>
        public bool HearsUnplaced(TribeId tribe)
        {
            IVisibilityView fog = World?.Visibility;
            return fog == null || !fog.Enabled || Viewer.IsNeutral || tribe.IsNeutral || (fog.PartnersOf(Viewer) & (1 << tribe.Index)) != 0;
        }
    }
}
