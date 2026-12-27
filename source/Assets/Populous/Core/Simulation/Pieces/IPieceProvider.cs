using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>Registers pieces (the built-in C# ones; mods use JSON and Lua, plan Q3).</summary>
    public interface IPieceProvider
    {
        /// <summary>Adds this provider's pieces.</summary>
        void Register(PieceRegistry registry);
    }
}
