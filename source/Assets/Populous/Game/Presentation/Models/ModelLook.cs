using System;
using Populous.Data.Appearance;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The shapes one entity definition is drawn with in a model set: one or more choices (the original picks a hut shape
    /// or a rock per thing), each a shape for every tribe layer 0 … 3 (or one shape for every owner), and the rule that
    /// picks the choice.
    /// </summary>
    public sealed class ModelLook
    {
        /// <summary>Map units per cell (the original's 512).</summary>
        private const int UnitsPerCell = 512;

        private readonly ModelShape[][] _choices;

        /// <summary>A look; every array must hold 1 or 4 shapes.</summary>
        public ModelLook(ModelShape[][] choices, bool isPlaceholder, ModelChoiceRule choose = ModelChoiceRule.Cell,
            ModelFlamePhase flamePhase = ModelFlamePhase.Shared, SiteLookDefinition site = null)
        {
            if (choices == null || choices.Length == 0)
            {
                throw new ArgumentException("a model look needs a choice", nameof(choices));
            }

            _choices = choices;
            IsPlaceholder = isPlaceholder;
            Choose = choose;
            FlamePhase = flamePhase;
            Site = site;
        }

        /// <summary>True for the look shown when a definition has no model.</summary>
        public bool IsPlaceholder { get; }

        /// <summary>How a choice is picked.</summary>
        public ModelChoiceRule Choose { get; }

        /// <summary>Where the animated flame faces start: the turn's shared frame, or one per entity.</summary>
        public ModelFlamePhase FlamePhase { get; }

        /// <summary>How a worship site shows its state (null: not a site look).</summary>
        public SiteLookDefinition Site { get; }

        /// <summary>Number of choices.</summary>
        public int ChoiceCount => _choices.Length;

        /// <summary>The shape of a choice for a tribe layer (0 … 7; past the choice's shapes it wraps).</summary>
        public ModelShape Get(int choice, int layer)
        {
            ModelShape[] layers = _choices[(int)((uint)choice % (uint)_choices.Length)];
            return layers.Length == 1 ? layers[0] : layers[(int)((uint)layer % (uint)layers.Length)];
        }

        /// <summary>The choice an entity at a position shows (map units, 512 a cell), by the look's rule.</summary>
        public int ChoiceFor(int unitsX, int unitsZ)
        {
            if (_choices.Length <= 1 || Choose == ModelChoiceRule.Site)
            {
                return 0; // a site's state picks its choice (ModelView)
            }

            return Choose == ModelChoiceRule.Position
                ? PositionChoice(unitsX, unitsZ, _choices.Length)
                : ChoiceAt(FloorDiv(unitsX, UnitsPerCell), FloorDiv(unitsZ, UnitsPerCell), _choices.Length);
        }

        /// <summary>
        /// Which choice an entity shows: picked from its cell (<see cref="Simulation.Buildings.BuildingLookChoice"/>, the
        /// rule the simulation also uses for the points of a hut's shape).
        /// </summary>
        public static int ChoiceAt(int cellX, int cellZ, int choices) => Simulation.Buildings.BuildingLookChoice.At(cellX, cellZ, choices);

        /// <summary>The original's rock rule: ((x &gt;&gt; 6) + (z &gt;&gt; 6)) modulo the choices, x and z in map units.</summary>
        public static int PositionChoice(int unitsX, int unitsZ, int choices) =>
            choices <= 1 ? 0 : (int)((uint)((unitsX >> 6) + (unitsZ >> 6)) % (uint)choices);

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
    }
}
