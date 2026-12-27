using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Instance parameters a use may refer to as <c>"$name"</c> (plan F10, D7). The compiler writes the parameter's default in
    /// the argument slot and records the slot so each instance can patch it.
    /// </summary>
    public sealed class ParamScope
    {
        private readonly string[] _names;
        private readonly PieceParamType[] _types;

        /// <summary>A scope over <paramref name="names"/> with their types.</summary>
        public ParamScope(string[] names, PieceParamType[] types, int[] defaults)
        {
            _names = names;
            _types = types;
            Defaults = defaults;
        }

        /// <summary>Default value of each parameter (compiled).</summary>
        public int[] Defaults { get; }

        /// <summary>Pool offsets to patch, with the parameter index for each.</summary>
        public List<(int Offset, int Param)> Patches { get; } = new List<(int Offset, int Param)>();

        /// <summary>Index and type of a parameter, or −1.</summary>
        public int IndexOf(string name, out PieceParamType type)
        {
            for (int i = 0; i < _names.Length; i++)
            {
                if (string.Equals(_names[i], name, StringComparison.Ordinal))
                {
                    type = _types[i];
                    return i;
                }
            }

            type = default;
            return -1;
        }
    }
}
