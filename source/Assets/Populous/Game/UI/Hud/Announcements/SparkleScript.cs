using System;
using System.Collections.Generic;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// A sparkle sequence as data: how many, their colour, the stages, the recolourings, where the carrier starts, the dim and
    /// the sound to start with.
    /// </summary>
    public sealed class SparkleScript
    {
        /// <summary>A script.</summary>
        public SparkleScript(string id, int count, AnnounceColour colour, IReadOnlyList<SparkleStage> stages, IReadOnlyList<ColourStep> colours,
            SparkleCarrier carrier, bool dim, string startSound = null, bool landsReward = false)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Count = Math.Max(1, Math.Min(SparkleSequence.MaxSparkles, count));
            Colour = colour;
            Stages = stages ?? Array.Empty<SparkleStage>();
            Colours = colours ?? Array.Empty<ColourStep>();
            Carrier = carrier;
            Dim = dim;
            StartSound = startSound;
            LandsReward = landsReward;
        }

        /// <summary>Name.</summary>
        public string Id { get; }

        /// <summary>Sparkles (at most <see cref="SparkleSequence.MaxSparkles"/>).</summary>
        public int Count { get; }

        /// <summary>Colour of new sparkles.</summary>
        public AnnounceColour Colour { get; }

        /// <summary>The stages, in order.</summary>
        public IReadOnlyList<SparkleStage> Stages { get; }

        /// <summary>The recolourings, in order.</summary>
        public IReadOnlyList<ColourStep> Colours { get; }

        /// <summary>Where the carrier starts.</summary>
        public SparkleCarrier Carrier { get; }

        /// <summary>Darkens the 3D view while it runs.</summary>
        public bool Dim { get; }

        /// <summary>Sound at the start, or null.</summary>
        public string StartSound { get; }

        /// <summary>Its flight lands a reward (the grant at flight step 10).</summary>
        public bool LandsReward { get; }
    }
}
