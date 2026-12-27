using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Visibility;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The AI's sight is the match's fog of war (plan F13.12 A.6: AI = human): a tribe sees what its player would be shown
    /// (<see cref="IVisibilityView.IsShown(TribeId, CellCoord)"/>, allies' sight included).
    /// </summary>
    public sealed class LayerVisibility : IVisibilitySource
    {
        private readonly IVisibilityView _layer;

        /// <summary>Sight read from <paramref name="layer"/>.</summary>
        public LayerVisibility(IVisibilityView layer)
        {
            _layer = layer ?? throw new ArgumentNullException(nameof(layer));
        }

        /// <inheritdoc />
        public bool Sees(TribeId tribe, CellCoord cell) => _layer.IsShown(tribe, cell);
    }
}
