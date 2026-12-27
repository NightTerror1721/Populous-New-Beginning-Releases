using Populous.Simulation.Events;

namespace Populous.Simulation.Behaviours
{
    /// <summary>An event writer that drops everything: for activity changes made where no events are attached (tests, release).</summary>
    internal sealed class NullEventWriter : ISimEventWriter
    {
        /// <summary>The one instance.</summary>
        public static readonly NullEventWriter Instance = new NullEventWriter();

        private NullEventWriter()
        {
        }

        /// <inheritdoc />
        public void Emit(in SimEvent simEvent)
        {
        }
    }
}
