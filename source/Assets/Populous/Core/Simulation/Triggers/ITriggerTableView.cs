using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Pieces;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Triggers
{
    /// <summary>The level's triggers, read only (what presentation, UI and the console see of <see cref="TriggerTable"/>).</summary>
    public interface ITriggerTableView
    {
        /// <inheritdoc cref="TriggerTable.Count"/>
        int Count { get; }

        /// <summary>Trigger <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        CompiledTrigger this[int index] { get; }

        /// <inheritdoc cref="TriggerTable.State"/>
        ref readonly TriggerState State(int index);

        /// <inheritdoc cref="TriggerTable.ConditionBlock"/>
        ReadOnlySpan<int> ConditionBlock(int trigger, int condition);

        /// <inheritdoc cref="TriggerTable.IsHeld"/>
        bool IsHeld(int index);
    }
}
