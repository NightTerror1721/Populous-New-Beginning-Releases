using System;
using System.Collections.Generic;

namespace Populous.Simulation.Loop
{
    /// <summary>
    /// The ordered systems of a match. The order is part of the rules, so it is explicit and documented ("System order"); later
    /// phases and mods place their systems by name with <see cref="InsertBefore"/> and <see cref="InsertAfter"/>. Names are
    /// unique. Built once, before the match starts.
    /// </summary>
    public sealed class SimSystemList
    {
        private readonly List<ISimSystem> _systems = new List<ISimSystem>();

        /// <summary>Number of systems.</summary>
        public int Count => _systems.Count;

        /// <summary>The system at <paramref name="index"/> in run order.</summary>
        public ISimSystem this[int index] => _systems[index];

        /// <summary>Appends <paramref name="system"/> at the end of the order.</summary>
        /// <exception cref="ArgumentException">Its name is empty or already used.</exception>
        public SimSystemList Add(ISimSystem system)
        {
            Check(system);
            _systems.Add(system);
            return this;
        }

        /// <summary>Places <paramref name="system"/> just before the system named <paramref name="anchor"/>.</summary>
        /// <exception cref="ArgumentException">Its name is empty or already used, or no system is named <paramref name="anchor"/>.</exception>
        public SimSystemList InsertBefore(string anchor, ISimSystem system)
        {
            Check(system);
            _systems.Insert(IndexOfAnchor(anchor), system);
            return this;
        }

        /// <summary>Places <paramref name="system"/> just after the system named <paramref name="anchor"/>.</summary>
        /// <exception cref="ArgumentException">Its name is empty or already used, or no system is named <paramref name="anchor"/>.</exception>
        public SimSystemList InsertAfter(string anchor, ISimSystem system)
        {
            Check(system);
            _systems.Insert(IndexOfAnchor(anchor) + 1, system);
            return this;
        }

        /// <summary>The index of the system named <paramref name="name"/>, or −1.</summary>
        public int IndexOf(string name)
        {
            for (int i = 0; i < _systems.Count; i++)
            {
                if (string.Equals(_systems[i].Name, name, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>A copy of the order, as the array the loop runs.</summary>
        internal ISimSystem[] Freeze() => _systems.ToArray();

        private void Check(ISimSystem system)
        {
            if (system == null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (string.IsNullOrEmpty(system.Name))
            {
                throw new ArgumentException("a system needs a name", nameof(system));
            }

            if (IndexOf(system.Name) >= 0)
            {
                throw new ArgumentException("a system named '" + system.Name + "' is already in the list", nameof(system));
            }
        }

        private int IndexOfAnchor(string anchor)
        {
            int index = IndexOf(anchor);
            if (index < 0)
            {
                throw new ArgumentException("no system named '" + anchor + "' in the list", nameof(anchor));
            }

            return index;
        }
    }
}
