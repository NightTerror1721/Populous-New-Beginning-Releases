using System;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// The activity handlers of a match by kind number (plan F8, D2): an array grown at registration. Filled when the
    /// world is built (<see cref="StandardActivities"/>); read only once the match runs.
    /// </summary>
    public sealed class ActivityRegistry
    {
        private IUnitActivityHandler[] _handlers = new IUnitActivityHandler[16];
        private IStallWatchedActivity[] _stallWatched = new IStallWatchedActivity[16]; // by kind; null = not watched

        /// <summary>Adds <paramref name="handler"/> for its kind.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="handler"/> is null.</exception>
        /// <exception cref="ArgumentException">The none kind, or a kind registered twice.</exception>
        public void Register(IUnitActivityHandler handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            int value = handler.Kind.Value;
            if (value == 0)
            {
                throw new ArgumentException("the none kind has no handler", nameof(handler));
            }

            if (value >= _handlers.Length)
            {
                Array.Resize(ref _handlers, Math.Max(value + 1, _handlers.Length * 2));
                Array.Resize(ref _stallWatched, _handlers.Length);
            }

            if (_handlers[value] != null)
            {
                throw new ArgumentException("activity " + ActivityKinds.NameOf(handler.Kind) + " is registered twice", nameof(handler));
            }

            _handlers[value] = handler;
            _stallWatched[value] = handler as IStallWatchedActivity;
        }

        /// <summary>
        /// True when <paramref name="unit"/>'s activity is one the stall valve watches and it is walking towards its point now
        /// (<see cref="IStallWatchedActivity"/>); false for none, an unknown kind or an activity that stands still on purpose.
        /// </summary>
        public bool WatchesStall(in Entities.UnitData unit)
        {
            int value = unit.Activity.Kind.Value;
            IStallWatchedActivity watched = value < _stallWatched.Length ? _stallWatched[value] : null;
            return watched != null && watched.IsWalkingTo(in unit);
        }

        /// <summary>The handler of <paramref name="kind"/>.</summary>
        /// <exception cref="ArgumentException">No handler for <paramref name="kind"/>.</exception>
        public IUnitActivityHandler Get(ActivityKind kind)
        {
            IUnitActivityHandler handler = kind.Value < _handlers.Length ? _handlers[kind.Value] : null;
            return handler ?? throw new ArgumentException("no handler for activity " + ActivityKinds.NameOf(kind), nameof(kind));
        }

        /// <summary>True when <paramref name="kind"/> has a handler.</summary>
        public bool Contains(ActivityKind kind) => kind.Value < _handlers.Length && _handlers[kind.Value] != null;
    }
}
