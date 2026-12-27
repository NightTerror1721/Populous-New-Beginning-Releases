namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// Times the systems of a <see cref="Loop.GameLoop"/> tick by tick (plan F18.1 P0). The loop calls it only when one is
    /// attached, so a match without a timer pays nothing. An implementation reads a clock outside the simulation (the
    /// player's high-resolution timer) and must not allocate: it runs inside every tick.
    /// </summary>
    public interface ISystemTimer
    {
        /// <summary>Tick <paramref name="tick"/> starts (before its due commands are applied).</summary>
        void BeginTick(long tick);

        /// <summary>System <paramref name="index"/> of the loop starts its tick.</summary>
        void BeginSystem(int index);

        /// <summary>System <paramref name="index"/> of the loop ends its tick.</summary>
        void EndSystem(int index);

        /// <summary>Tick <paramref name="tick"/> ends (after the last system, before any hash checkpoint).</summary>
        void EndTick(long tick);
    }
}
