namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// What a match extension offers to <see cref="DebugExtensionCommand"/>: it checks and applies its own operations,
    /// inside the tick, so the change is deterministic and in the replay.
    /// </summary>
    public interface IExtensionDebugTarget
    {
        /// <summary>Why <paramref name="command"/> cannot be applied at <paramref name="tick"/>, or <see cref="CommandRejectReason.None"/>.</summary>
        CommandRejectReason Validate(in DebugExtensionCommand command, long tick);

        /// <summary>Applies a validated <paramref name="command"/> at <paramref name="tick"/>.</summary>
        void Apply(in DebugExtensionCommand command, long tick);
    }
}
