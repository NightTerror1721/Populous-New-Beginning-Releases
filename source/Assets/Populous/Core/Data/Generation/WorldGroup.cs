using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>A named group of worlds with a similar look (plan F19.6 §3.8): the Auto world is a seeded pick in it.</summary>
    public sealed class WorldGroup
    {
        private readonly string[] _worlds;

        /// <summary>The group <paramref name="id"/> of <paramref name="worlds"/> (world ids, at least one).</summary>
        public WorldGroup(string id, IReadOnlyList<string> worlds)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("a world group needs an id", nameof(id));
            }

            if (worlds == null || worlds.Count == 0)
            {
                throw new ArgumentException("a world group needs worlds", nameof(worlds));
            }

            Id = id;
            _worlds = new string[worlds.Count];
            for (int i = 0; i < worlds.Count; i++)
            {
                _worlds[i] = worlds[i];
            }
        }

        /// <summary>Group id ("temperate").</summary>
        public string Id { get; }

        /// <summary>The worlds, in file order.</summary>
        public IReadOnlyList<string> Worlds => _worlds;
    }
}
