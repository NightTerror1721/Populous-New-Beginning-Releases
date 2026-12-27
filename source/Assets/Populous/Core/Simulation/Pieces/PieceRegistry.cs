using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Every piece a match can use, by id (plan F10.1, D3). Providers add pieces, then <see cref="Freeze"/> orders them by id
    /// (ordinal), so indices do not depend on registration order; the fingerprint of all schemas goes into the content hash.
    /// </summary>
    public sealed class PieceRegistry
    {
        private readonly Dictionary<string, IPiece> _byId = new Dictionary<string, IPiece>(StringComparer.Ordinal);
        private IPiece[] _pieces;
        private PieceSchema[] _schemas;
        private Dictionary<string, int> _index;

        /// <summary>True once <see cref="Freeze"/> ran: no more pieces, indices fixed.</summary>
        public bool IsFrozen => _pieces != null;

        /// <summary>Pieces registered.</summary>
        public int Count => _byId.Count;

        /// <summary>Schemas in index order (frozen registries only).</summary>
        public IReadOnlyList<PieceSchema> Schemas => _schemas ?? throw new InvalidOperationException("the registry is not frozen");

        /// <summary>The piece at an index.</summary>
        public IPiece this[int index] => (_pieces ?? throw new InvalidOperationException("the registry is not frozen"))[index];

        /// <summary>A registry with the built-in pieces, frozen.</summary>
        public static PieceRegistry Standard()
        {
            var registry = new PieceRegistry();
            new StandardPieces().Register(registry);
            registry.Freeze();
            return registry;
        }

        /// <summary>Adds a piece.</summary>
        /// <exception cref="InvalidOperationException">The registry is frozen.</exception>
        /// <exception cref="ArgumentException">No schema, or the id is taken.</exception>
        public void Add(IPiece piece)
        {
            if (IsFrozen)
            {
                throw new InvalidOperationException("the piece registry is frozen");
            }

            PieceSchema schema = piece?.Schema ?? throw new ArgumentException("a piece needs a schema", nameof(piece));
            if (_byId.ContainsKey(schema.Id))
            {
                throw new ArgumentException("piece \"" + schema.Id + "\" is registered twice", nameof(piece));
            }

            bool familyFits = schema.Family switch
            {
                PieceFamily.Action => piece is IActionPiece,
                PieceFamily.Reward => piece is IRewardPiece,
                PieceFamily.Condition => piece is IConditionPiece,
                PieceFamily.Mover => piece is IMoverPiece,
                _ => false,
            };
            if (!familyFits)
            {
                throw new ArgumentException("piece \"" + schema.Id + "\" does not implement its family " + schema.Family, nameof(piece));
            }

            _byId.Add(schema.Id, piece);
        }

        /// <summary>Fixes the indices (ordinal id order). Calling it twice does nothing.</summary>
        public void Freeze()
        {
            if (IsFrozen)
            {
                return;
            }

            var ids = new List<string>(_byId.Keys);
            ids.Sort(StringComparer.Ordinal);
            var pieces = new IPiece[ids.Count];
            var schemas = new PieceSchema[ids.Count];
            var index = new Dictionary<string, int>(ids.Count, StringComparer.Ordinal);
            for (int i = 0; i < ids.Count; i++)
            {
                pieces[i] = _byId[ids[i]];
                schemas[i] = pieces[i].Schema;
                index.Add(ids[i], i);
            }

            _schemas = schemas;
            _index = index;
            _pieces = pieces;
        }

        /// <summary>The index of a piece id (frozen registries only).</summary>
        public bool TryGet(string id, out int index)
        {
            if (_index == null)
            {
                throw new InvalidOperationException("the registry is not frozen");
            }

            if (id != null && _index.TryGetValue(id, out index))
            {
                return true;
            }

            index = -1;
            return false;
        }

        /// <summary>A fingerprint of every schema in index order.</summary>
        public uint Fingerprint()
        {
            uint hash = 2166136261u;
            foreach (PieceSchema schema in Schemas)
            {
                hash = (hash ^ schema.Fingerprint()) * 16777619u;
            }

            return hash;
        }
    }
}
