using System;
using System.Collections.Generic;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// The <see cref="IExtensionDebugTarget"/>s of one match, by id: the extensions register theirs while they attach
    /// (<see cref="Matches.MatchExtensionContext.AddDebugTarget"/>); a replay or save played without the extension has none
    /// and its commands are refused.
    /// </summary>
    public sealed class ExtensionDebugTargets
    {
        private readonly Dictionary<ushort, IExtensionDebugTarget> _targets = new Dictionary<ushort, IExtensionDebugTarget>();

        /// <summary>Registers <paramref name="target"/> as <paramref name="id"/> (not 0, once per match).</summary>
        /// <exception cref="ArgumentException">The id is 0 or already taken.</exception>
        public void Register(ushort id, IExtensionDebugTarget target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (id == 0 || _targets.ContainsKey(id))
            {
                throw new ArgumentException("debug target id " + id + " is 0 or already registered", nameof(id));
            }

            _targets.Add(id, target);
        }

        /// <summary>The target registered as <paramref name="id"/>.</summary>
        public bool TryGet(ushort id, out IExtensionDebugTarget target) => _targets.TryGetValue(id, out target);
    }
}
