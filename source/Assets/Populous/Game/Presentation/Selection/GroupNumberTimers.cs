using System;
using Populous.Core.Identity;
using Populous.Simulation.Events;
using Populous.Simulation.Selection;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// Which command groups of the local tribe show their numbers now (plan F6.7, D19, Q19): a group starts showing when
    /// <c>selection.group-shown</c> arrives for it, stays while its key is held, and stops
    /// <see cref="SelectionStyle.GroupNumberSeconds"/> after the key is released, as the original keeps its 6-frame
    /// timer topped up while a digit key is down. From an event, so replays show the numbers too. No allocation.
    /// </summary>
    public sealed class GroupNumberTimers : ISimEventListener
    {
        private readonly float[] _remaining = new float[CommandGroupMask.MaxGroups + 1];
        private readonly SelectionStyle _style;

        /// <summary>Timers for <paramref name="style"/>'s duration.</summary>
        public GroupNumberTimers(SelectionStyle style)
        {
            _style = style ?? throw new ArgumentNullException(nameof(style));
        }

        /// <summary>The tribe whose numbers show (the local player's).</summary>
        public TribeId LocalTribe { get; set; }

        /// <summary>The groups showing now.</summary>
        public CommandGroupMask Shown { get; private set; }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind != SimEventKinds.SelectionGroupShown || GroupShownEvent.ReadTribe(events[i]) != LocalTribe)
                {
                    continue;
                }

                int group = GroupShownEvent.ReadGroup(events[i]);
                if (group >= 1 && group < _remaining.Length)
                {
                    _remaining[group] = Math.Max(_remaining[group], _style.GroupNumberSeconds);
                    Shown = Shown.With(group);
                }
            }
        }

        /// <summary>
        /// Advances the timers by <paramref name="deltaSeconds"/>; a showing group whose key is in <paramref name="heldKeys"/>
        /// keeps its full time.
        /// </summary>
        public void Tick(float deltaSeconds, CommandGroupMask heldKeys)
        {
            CommandGroupMask shown = CommandGroupMask.None;
            for (int group = 1; group < _remaining.Length; group++)
            {
                if (_remaining[group] <= 0f)
                {
                    continue;
                }

                _remaining[group] = heldKeys.Contains(group) ? _style.GroupNumberSeconds : _remaining[group] - deltaSeconds;
                if (_remaining[group] > 0f)
                {
                    shown = shown.With(group);
                }
            }

            Shown = shown;
        }

        /// <summary>Stops every number (a new match).</summary>
        public void Clear()
        {
            Array.Clear(_remaining, 0, _remaining.Length);
            Shown = CommandGroupMask.None;
        }
    }
}
