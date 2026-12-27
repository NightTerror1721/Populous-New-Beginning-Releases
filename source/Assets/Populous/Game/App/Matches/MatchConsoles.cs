using System;
using System.Collections.Generic;

namespace Populous.App.Matches
{
    /// <summary>
    /// The console command objects of the match on screen (plan F4.9): registered with Quantum Console while the match runs
    /// and dropped together when it ends, so the console's commands only ever act on the match on screen.
    /// </summary>
    public sealed class MatchConsoles
    {
        // Quantum Console keys its objects by their static type, so each one is dropped through its own typed call.
        private readonly List<Action> _drops = new List<Action>();

        /// <summary>The command objects registered now.</summary>
        public int Count => _drops.Count;

        /// <summary>Registers <paramref name="commands"/> until <see cref="Clear"/>; returns it.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="commands"/> is null.</exception>
        public T Add<T>(T commands) where T : class
        {
            if (commands == null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            QFSW.QC.QuantumRegistry.RegisterObject(commands);
            _drops.Add(() => QFSW.QC.QuantumRegistry.DeregisterObject(commands));
            return commands;
        }

        /// <summary>Deregisters every command object.</summary>
        public void Clear()
        {
            for (int i = 0; i < _drops.Count; i++)
            {
                _drops[i]();
            }

            _drops.Clear();
        }
    }
}
