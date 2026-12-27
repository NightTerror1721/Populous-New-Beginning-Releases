using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// What a piece declares (plan F10.1, D2): id, family, parameters in argument order, int state words it needs per instance
    /// and a one-line summary for the generated catalogue. Args reach the piece as one int per parameter, in this order.
    /// </summary>
    public sealed class PieceSchema
    {
        private readonly PieceParam[] _params;

        /// <summary>A schema.</summary>
        /// <exception cref="ArgumentException">Empty id, negative state, or a parameter name listed twice.</exception>
        public PieceSchema(string id, PieceFamily family, string summary, int stateWords, params PieceParam[] parameters)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("a piece needs an id", nameof(id));
            }

            if (stateWords < 0)
            {
                throw new ArgumentException("piece \"" + id + "\": state words cannot be negative", nameof(stateWords));
            }

            _params = parameters ?? Array.Empty<PieceParam>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (PieceParam parameter in _params)
            {
                if (!names.Add(parameter.Name))
                {
                    throw new ArgumentException("piece \"" + id + "\": parameter \"" + parameter.Name + "\" is listed twice");
                }
            }

            Id = id;
            Family = family;
            Summary = summary ?? string.Empty;
            StateWords = stateWords;
        }

        /// <summary>Id used in content ("push").</summary>
        public string Id { get; }

        /// <summary>Family.</summary>
        public PieceFamily Family { get; }

        /// <summary>Parameters in argument order.</summary>
        public IReadOnlyList<PieceParam> Params => _params;

        /// <summary>Int state words per use and instance.</summary>
        public int StateWords { get; }

        /// <summary>One line for the catalogue.</summary>
        public string Summary { get; }

        /// <summary>Index of a parameter, or −1.</summary>
        public int IndexOf(string name)
        {
            for (int i = 0; i < _params.Length; i++)
            {
                if (string.Equals(_params[i].Name, name, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>A stable fingerprint of the schema (for the content hash): id, family, state and every parameter.</summary>
        public uint Fingerprint()
        {
            uint hash = Mix(2166136261u, Id);
            hash = (hash ^ (uint)Family) * 16777619u;
            hash = (hash ^ (uint)StateWords) * 16777619u;
            foreach (PieceParam p in _params)
            {
                hash = Mix(hash, p.Name);
                hash = (hash ^ (uint)p.Type) * 16777619u;
                hash = (hash ^ (uint)p.Default) * 16777619u;
                hash = (hash ^ (uint)p.Min) * 16777619u;
                hash = (hash ^ (uint)p.Max) * 16777619u;
            }

            return hash;
        }

        private static uint Mix(uint hash, string text)
        {
            foreach (char c in text)
            {
                hash = (hash ^ c) * 16777619u;
            }

            return hash;
        }
    }
}
