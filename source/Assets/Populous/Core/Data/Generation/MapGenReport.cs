using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>The measures of a generated map (plan F19.6 §3.9): per seat metrics, fairness, attempt, world.</summary>
    public sealed class MapGenReport
    {
        private readonly TribeMapMetrics[] _tribes;

        /// <summary>A report.</summary>
        public MapGenReport(IReadOnlyList<TribeMapMetrics> tribes, int fairnessPercent, int attempt, bool uneven, string world,
            MapSymmetry symmetry, MapGenRejection rejection, int objects, bool shapeChanged = false)
        {
            _tribes = new TribeMapMetrics[tribes?.Count ?? 0];
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i] = tribes[i];
            }

            FairnessPercent = fairnessPercent;
            Attempt = attempt;
            Uneven = uneven;
            World = world ?? throw new ArgumentNullException(nameof(world));
            Symmetry = symmetry;
            Rejection = rejection;
            Objects = objects;
            ShapeChanged = shapeChanged;
        }

        /// <summary>Per seat.</summary>
        public IReadOnlyList<TribeMapMetrics> Tribes => _tribes;

        /// <summary>Smallest min/max ratio over the metrics, %.</summary>
        public int FairnessPercent { get; }

        /// <summary>The attempt kept (seed + attempt).</summary>
        public int Attempt { get; }

        /// <summary>True when a seat weight is not 1 (fairness not required).</summary>
        public bool Uneven { get; }

        /// <summary>The world id.</summary>
        public string World { get; }

        /// <summary>The symmetry used.</summary>
        public MapSymmetry Symmetry { get; }

        /// <summary>None, or why every attempt failed (the best one is still returned).</summary>
        public MapGenRejection Rejection { get; }

        /// <summary>Generated objects (trees, wild people, heads, plants).</summary>
        public int Objects { get; }

        /// <summary>
        /// True when land % or coast left the base map unplayable and the map of the spec's own shape was taken instead (plan
        /// F19.6 §9.1 K2): the skirmish screen says the map had to change.
        /// </summary>
        public bool ShapeChanged { get; }

        /// <summary>True when the map passed validation.</summary>
        public bool Valid => Rejection == MapGenRejection.None;
    }
}
