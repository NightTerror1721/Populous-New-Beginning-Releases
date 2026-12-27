using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Visibility;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// What the viewing tribe is shown under the grey fog (plan F13.12 PR C), for every view that draws things of the match:
    /// its own and its partners' things always, others' while their cell is in sight; out of sight, the buildings and scenery it
    /// remembers. Inactive (everything shown as it is) without the line-of-sight rule, for a spectator and for a tribe that
    /// ignores the fog. It answers as of the memory's last update, so a thing and its memory never show together.
    /// </summary>
    public sealed class ViewerSight
    {
        private IVisibilityView _view;
        private byte _partners;

        /// <summary>The grey fog applies to the viewer.</summary>
        public bool Active { get; private set; }

        /// <summary>The viewing tribe.</summary>
        public TribeId Viewer { get; private set; }

        /// <summary>The tribes' memories (null while not <see cref="Active"/>).</summary>
        public ITribeMemoryView Memory { get; private set; }

        /// <summary>The buildings the viewer remembers (null while not <see cref="Active"/>).</summary>
        public MemoryRecords<BuildingData> Buildings { get; private set; }

        /// <summary>The scenery the viewer remembers (null while not <see cref="Active"/>).</summary>
        public MemoryRecords<SceneryData> Scenery { get; private set; }

        /// <summary>Changes when what is shown or remembered may have changed.</summary>
        public int Version => Active ? Memory.Version : -1;

        /// <summary>Takes the match's fog and the viewer (once a frame, before the views).</summary>
        public void Refresh(IVisibilityView view, TribeId viewer)
        {
            _view = view;
            Viewer = viewer;
            Active = view.HasMemory(viewer);
            Memory = Active ? view.Memory : null;
            Buildings = view.RememberedBuildings(viewer);
            Scenery = view.RememberedScenery(viewer);
            _partners = Active ? view.PartnersOf(viewer) : (byte)0;
        }

        /// <summary>True when the viewer is not shown a live thing of <paramref name="owner"/> at <paramref name="at"/>.</summary>
        public bool Hides(TribeId owner, WorldCoord at) => Active && (owner.IsNeutral || (_partners & (1 << owner.Index)) == 0)
            && !Memory.IsShown(Viewer, _view.Metrics.CellIndex(_view.Metrics.CellOf(at)));
    }
}
