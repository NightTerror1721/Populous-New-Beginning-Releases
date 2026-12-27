namespace Populous.UI.Debug
{
    /// <summary>
    /// What the debug overlay shows (plan F4.8), as plain numbers so the UI does not depend on how the match is run.
    /// Implemented by the App's match runner.
    /// </summary>
    public interface ISimDebugSource
    {
        /// <summary>True while a match is bound (otherwise the overlay says so and shows nothing else).</summary>
        bool HasMatch { get; }

        /// <summary>Ticks completed.</summary>
        long Tick { get; }

        /// <summary>Ticks run in the last whole second of real time.</summary>
        int TicksPerSecond { get; }

        /// <summary>Frames drawn in the last whole second.</summary>
        int FramesPerSecond { get; }

        /// <summary>Average cost of a tick in the last second, in microseconds.</summary>
        int MicrosPerTickAverage { get; }

        /// <summary>Worst cost of a tick in the last second, in microseconds.</summary>
        int MicrosPerTickMax { get; }

        /// <summary>The last state hash taken (about once per second of game time).</summary>
        uint LastHash { get; }

        /// <summary>Tick of <see cref="LastHash"/>, −1 before the first.</summary>
        long LastHashTick { get; }

        /// <summary>Entities in the world.</summary>
        int EntityCount { get; }

        /// <summary>Game speed multiplier (1 … 5, more in debug).</summary>
        int SpeedMultiplier { get; }

        /// <summary>True while paused.</summary>
        bool IsPaused { get; }

        /// <summary>Times the event buffer had to grow (should stay 0).</summary>
        int EventBufferGrowths { get; }
    }
}
