using System;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// How the spectator's camera moves between and during shots (<c>camera { … }</c> of director.json): a slow turn while the
    /// director drives, slower glides to near shots, a zoom per interest kind, and a slow flyby over a tribe's buildings while
    /// touring. Presentation only: none of it touches the match.
    /// </summary>
    public sealed class SpectatorCameraStyle
    {
        /// <summary>The shipped values.</summary>
        public static SpectatorCameraStyle Default { get; } = new SpectatorCameraStyle(12, 24, 350, 30, -25, 150, 12);

        /// <summary>A style of these values.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A value outside its range.</exception>
        public SpectatorCameraStyle(int orbitStepsPerSecond, int nearCells, int nearPanPermille, int zoomPercentPerSecond, int tourZoom,
            int flybyCellsPerMinute, int flybyBuildings)
        {
            OrbitStepsPerSecond = Check(orbitStepsPerSecond, 0, 256, nameof(orbitStepsPerSecond));
            NearCells = Check(nearCells, 0, 256, nameof(nearCells));
            NearPanPermille = Check(nearPanPermille, 50, 1000, nameof(nearPanPermille));
            ZoomPercentPerSecond = Check(zoomPercentPerSecond, 1, 200, nameof(zoomPercentPerSecond));
            TourZoom = Check(tourZoom, -100, 100, nameof(tourZoom));
            FlybyCellsPerMinute = Check(flybyCellsPerMinute, 0, 1920, nameof(flybyCellsPerMinute));
            FlybyBuildings = Check(flybyBuildings, 0, 64, nameof(flybyBuildings));
        }

        /// <summary>Heading steps (2,048 a turn) per second the view turns while the director drives; 0 = no turn. The way flips each shot.</summary>
        public int OrbitStepsPerSecond { get; }

        /// <summary>A shot at most this many cells away is glided to slowly (<see cref="NearPanPermille"/>); farther: the "zoom to" speed.</summary>
        public int NearCells { get; }

        /// <summary>Speed of a near glide, ‰ of the "zoom to" cruise.</summary>
        public int NearPanPermille { get; }

        /// <summary>How fast the zoom reaches a shot's (percent of the whole range per second).</summary>
        public int ZoomPercentPerSecond { get; }

        /// <summary>Zoom while touring the tribes, −100 (farthest) … 100 (nearest); a kind's own is <see cref="InterestKindRule.Zoom"/>.</summary>
        public int TourZoom { get; }

        /// <summary>
        /// While touring, how fast the view flies over the tribe's buildings (cells per minute); 0 = stay on the stop.
        /// </summary>
        public int FlybyCellsPerMinute { get; }

        /// <summary>At most this many of the tribe's buildings make one flyby (spread over all of them); 0 = stay on the stop.</summary>
        public int FlybyBuildings { get; }

        private static int Check(int value, int min, int max, string name)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(name, value, "expected " + min + " … " + max);
            }

            return value;
        }
    }
}
