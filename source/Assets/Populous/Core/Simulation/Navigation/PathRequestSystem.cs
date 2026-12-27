using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Navigation
{
    /// <summary>First movement system of a tick (plan F7, §3.3): answers queued route requests within the tick's budget.</summary>
    public sealed class PathRequestSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "units.path-requests";

        private readonly PathService _service;
        private readonly IRouteSink _sink;

        /// <summary>A system that feeds <paramref name="sink"/> from <paramref name="service"/>.</summary>
        public PathRequestSystem(PathService service, IRouteSink sink)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            _sink.Begin(context.Tick, context.Events);
            _service.Process(_sink, context.Tick);
        }
    }
}
