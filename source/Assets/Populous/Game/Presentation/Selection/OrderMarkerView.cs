using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Terrain;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The sparkle where the local tribe's move orders go (item 3: the original's small sparkle effect, centred on the clicked
    /// cell as in the 1.5). Driven by <c>order.issued</c>, so it shows only accepted orders, and replays show them too. A fixed
    /// pool: a new order past the pool replaces the oldest. Drawn by the <see cref="SelectionOverlay"/> at the point's place on
    /// the bent ground. Off when <see cref="Enabled"/> is false (the player's <i>destination marker</i> setting, read every
    /// frame). No allocation after construction.
    /// </summary>
    public sealed class OrderMarkerView : ISimEventListener
    {
        private readonly SelectionStyle _style;
        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly MapMetrics _metrics;
        private readonly WorldCoord[] _points;
        private readonly float[] _ages;
        private int _count;

        /// <summary>Markers over <paramref name="ground"/>, at most <paramref name="poolSize"/> at once.</summary>
        public OrderMarkerView(SelectionStyle style, TerrainSampler ground, TerrainScale scale, MapMetrics metrics, int poolSize = 8)
        {
            if (poolSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(poolSize));
            }

            _style = style != null ? style : throw new ArgumentNullException(nameof(style));
            _ground = ground; // a struct: its constructor already refuses a null grid
            _scale = scale;
            _metrics = metrics;
            _points = new WorldCoord[poolSize];
            _ages = new float[poolSize];
        }

        /// <summary>The tribe whose orders show (the local player's).</summary>
        public TribeId LocalTribe { get; set; }

        /// <summary>Whether markers show; turning it off drops the ones showing.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                _enabled = value;
                if (!value)
                {
                    _count = 0;
                }
            }
        }

        private bool _enabled = true;

        /// <summary>Markers showing now.</summary>
        public int ActiveCount => _count;

        /// <summary>Pool size.</summary>
        public int Capacity => _points.Length;

        /// <summary>The ground point of marker <paramref name="index"/> (0 … <see cref="ActiveCount"/> − 1).</summary>
        public WorldCoord PointAt(int index) => _points[index];

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (!_enabled)
            {
                return;
            }

            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind != SimEventKinds.OrderIssued || OrderIssuedEvent.ReadTribe(events[i]) != LocalTribe
                    || OrderIssuedEvent.ReadKind(events[i]) != OrderKind.Move)
                {
                    continue;
                }

                Push(OrderIssuedEvent.ReadDestination(events[i]));
            }
        }

        /// <summary>
        /// A sparkle at <paramref name="point"/> for a click on the ground that ordered nothing (no selection): the 1.5
        /// flashes every click there. Local only; an order's sparkle comes from its event.
        /// </summary>
        public void AddClick(WorldCoord point)
        {
            if (_enabled)
            {
                Push(point);
            }
        }

        private void Push(WorldCoord point)
        {
            if (_count == _points.Length)
            {
                Remove(0); // the oldest makes room
            }

            // The 1.5 puts the sparkle at the centre of the clicked cell: ((x & mask) · 0x100 + half a cell), not at the exact
            // point as 1998's the original did.
            _points[_count] = _metrics.CellCenter(_metrics.CellOf(point));
            _ages[_count] = 0f;
            _count++;
        }

        /// <summary>Ages the markers by <paramref name="deltaSeconds"/>; those past the style's lifetime go.</summary>
        public void Refresh(float deltaSeconds)
        {
            float life = Mathf.Max(_style.DestinationSeconds, 0.01f);
            for (int i = _count - 1; i >= 0; i--)
            {
                _ages[i] += deltaSeconds / life;
                if (_ages[i] >= 1f)
                {
                    Remove(i);
                }
            }
        }

        /// <summary>Adds the markers on screen to <paramref name="overlay"/> for this frame's camera.</summary>
        public void AddTo(SelectionOverlay overlay, in ScreenProjector projector, in CameraFrame frame)
        {
            for (int i = 0; i < _count; i++)
            {
                WorldCoord point = _metrics.Wrap(_points[i]);
                Vector2 cells = frame.NearestCopy(new Vector2(point.UnitsX, point.UnitsZ) / MapMetrics.UnitsPerCell);
                var drawn = new Vector3(cells.x, _scale.HeightToUnits(_ground.HeightAt(point)), cells.y);
                if (projector.TryProject(frame.Bend(drawn), out Vector2 screen, out _))
                {
                    overlay.AddSparkle(screen, _ages[i]);
                }
            }
        }

        /// <summary>Drops every marker (a new match).</summary>
        public void Clear() => _count = 0;

        private void Remove(int index)
        {
            for (int i = index; i < _count - 1; i++)
            {
                _points[i] = _points[i + 1];
                _ages[i] = _ages[i + 1];
            }

            _count--;
        }
    }
}
