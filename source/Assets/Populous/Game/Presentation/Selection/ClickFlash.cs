using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The flash of the thing just clicked: for a few ticks of the animation clock (<see cref="SelectionPulse"/>) the clicked
    /// person's brackets or the clicked object's outline show at full strength and flicker on every other tick instead of
    /// pulsing.
    /// </summary>
    public sealed class ClickFlash
    {
        private EntityId _target;
        private double _until;
        private CellCoord _cell;
        private bool _hasCell;

        /// <summary>Flashes <paramref name="target"/> for <paramref name="ticks"/> clock ticks from <paramref name="now"/> seconds.</summary>
        public void Start(EntityId target, double now, int ticks)
        {
            _target = target;
            _hasCell = false;
            _until = now + (System.Math.Max(ticks, 0) / SelectionPulse.TicksPerSecond);
        }

        /// <summary>Flashes the guard post marker on <paramref name="cell"/> (it has no entity id) for <paramref name="ticks"/> clock ticks.</summary>
        public void Start(CellCoord cell, double now, int ticks)
        {
            _target = EntityId.None;
            _cell = cell;
            _hasCell = true;
            _until = now + (System.Math.Max(ticks, 0) / SelectionPulse.TicksPerSecond);
        }

        /// <summary>True while the marker on <paramref name="cell"/> flashes at <paramref name="now"/> seconds.</summary>
        public bool IsOn(CellCoord cell, double now) => _hasCell && cell == _cell && now < _until;

        /// <summary>The outline's intensity for the marker on <paramref name="cell"/>, as <see cref="Level(EntityId, double, int)"/>.</summary>
        public int Level(CellCoord cell, double now, int pulse) =>
            !IsOn(cell, now) ? pulse : (EvenTick(now) ? SelectionPulse.Full : -1);

        /// <summary>True while <paramref name="target"/> flashes at <paramref name="now"/> seconds.</summary>
        public bool IsOn(EntityId target, double now) => !_target.IsNone && target == _target && now < _until;

        /// <summary>
        /// The outline's intensity for <paramref name="target"/> at <paramref name="now"/>: <paramref name="pulse"/> normally;
        /// while it flashes, full on even ticks and hidden (negative) on odd ones (the 1.5's blinking outline).
        /// </summary>
        public int Level(EntityId target, double now, int pulse) =>
            !IsOn(target, now) ? pulse : (EvenTick(now) ? SelectionPulse.Full : -1);

        /// <summary>True on the even ticks of the clock, the flash's "on" half.</summary>
        public static bool EvenTick(double now) => (((long)(now * SelectionPulse.TicksPerSecond)) & 1) == 0;
    }
}
