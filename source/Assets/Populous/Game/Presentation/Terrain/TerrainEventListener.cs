using System;
using Populous.Simulation.Events;

namespace Populous.Presentation.Terrain
{
    /// <summary>Rebuilds the parts of the <see cref="TerrainView"/> named by each <see cref="SimEventKinds.TerrainChanged"/> event.</summary>
    public sealed class TerrainEventListener : ISimEventListener
    {
        private readonly TerrainView _view;

        /// <summary>A listener that refreshes <paramref name="view"/>.</summary>
        public TerrainEventListener(TerrainView view)
        {
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
        }

        /// <summary>
        /// The land as the viewer knows it (F13.12), or null: with one, a change only marks it, and whoever syncs it refreshes
        /// the regions that show.
        /// </summary>
        public Populous.Presentation.Fog.ViewGrid Land { get; set; }

        /// <summary>Tick of the last terrain change seen (−1 before the first; development status line).</summary>
        public long LastChangeTick { get; private set; } = -1;

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_view.Grid == null)
            {
                return;
            }

            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind == SimEventKinds.TerrainChanged)
                {
                    if (Land != null)
                    {
                        Land.LandChanged();
                    }
                    else
                    {
                        _view.Refresh(TerrainChangedEvent.ReadRegion(events[i], _view.Grid.Metrics));
                    }

                    LastChangeTick = events[i].Tick;
                }
            }
        }
    }
}
