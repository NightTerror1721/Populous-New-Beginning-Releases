namespace Populous.Input.Players
{
    /// <summary>The local player's gameplay settings (plan F6.5; saved by the options screen in F13).</summary>
    public sealed class PlayerSettings
    {
        /// <summary><i>Stay Selected</i>: the followers stay selected after an order. On, as the original (Q6, F6.0).</summary>
        public bool KeepSelectionAfterOrder { get; set; } = true;

        /// <summary>A small sparkle where a move order goes (Q9; drawn from F6.7). On, as the original.</summary>
        public bool ShowDestinationMarker { get; set; } = true;

        /// <summary>True to outline the cell a chosen spell will land on.</summary>
        public bool ShowSpellTargetCell { get; set; }

        /// <summary>Longest time between the clicks of a double-click (D22, Q17).</summary>
        public float DoubleClickSeconds { get; set; } = 0.3f;

        /// <summary>Longest time between the taps of a group key's double tap (D18, Q17; F6.6).</summary>
        public float DoubleTapSeconds { get; set; } = 0.3f;
    }
}
