namespace Populous.AI.Ports
{
    /// <summary>
    /// The narrow faces the managers show each other, resolved once from the tribe's modules: a manager asks another through
    /// these, never through its concrete class. A port is null when no module offers it (a reduced setup).
    /// </summary>
    internal sealed class AiPorts
    {
        /// <summary>Spells manager.</summary>
        public ISpellPlanner Spells { get; private set; }

        /// <summary>Terrain manager.</summary>
        public ITerrainPlanner Terrain { get; private set; }

        /// <summary>Transport manager.</summary>
        public IFleetPlanner Fleet { get; private set; }

        /// <summary>Construction manager.</summary>
        public IBuildRequests Construction { get; private set; }

        /// <summary>Economy manager.</summary>
        public IEconomyFacts Economy { get; private set; }

        /// <summary>Strategist.</summary>
        public ITargetChooser Strategist { get; private set; }

        /// <summary>Tactics manager.</summary>
        public IWaveSource Tactics { get; private set; }

        /// <summary>Military manager.</summary>
        public IMissionRunner Military { get; private set; }

        /// <summary>Defence posts (Defence).</summary>
        public IPostRegistry Posts { get; private set; }

        /// <summary>Takes each port from the one module that offers it; two modules offering the same port is a setup error.</summary>
        public void Resolve(IAiModule[] modules)
        {
            for (int i = 0; i < modules.Length; i++)
            {
                IAiModule module = modules[i];
                Spells = Take(Spells, module as ISpellPlanner, module);
                Terrain = Take(Terrain, module as ITerrainPlanner, module);
                Fleet = Take(Fleet, module as IFleetPlanner, module);
                Construction = Take(Construction, module as IBuildRequests, module);
                Economy = Take(Economy, module as IEconomyFacts, module);
                Strategist = Take(Strategist, module as ITargetChooser, module);
                Tactics = Take(Tactics, module as IWaveSource, module);
                Military = Take(Military, module as IMissionRunner, module);
                Posts = Take(Posts, module as IPostRegistry, module);
            }
        }

        private static T Take<T>(T current, T offered, IAiModule module) where T : class
        {
            if (offered == null)
            {
                return current;
            }

            if (current != null)
            {
                throw new System.InvalidOperationException(
                    "AI port " + typeof(T).Name + " is offered by two modules (the second: " + module.Id.Value + ")");
            }

            return offered;
        }
    }
}
