using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// What a script or the level asks of a defence post (posts plan D4; Lua <c>ai.defence:addPost</c>, F15.18+): a guard at
    /// <see cref="Cell"/>, a patrol from <see cref="Cell"/> to <see cref="To"/>, or the garrison of an own tower.
    /// </summary>
    public struct AiPostSpec
    {
        /// <summary>Guard, Patrol or Tower.</summary>
        public DefencePostKind Kind;

        /// <summary>The guarded cell, a patrol's first end (a tower post: its tower's cell).</summary>
        public CellCoord Cell;

        /// <summary>A patrol's second end.</summary>
        public CellCoord To;

        /// <summary>The own tower a Tower post garrisons.</summary>
        public EntityId Tower;

        /// <summary>Warriors wanted (guards and patrols).</summary>
        public int Warriors;

        /// <summary>Firewarriors wanted (guards and patrols); a tower takes one unit whatever these say.</summary>
        public int Firewarriors;

        /// <summary>How it is kept.</summary>
        public DefencePostMode Mode;

        /// <summary>0-100, or -1 for the AI's default for the kind.</summary>
        public int Relevance;

        /// <summary>The AI may not move, change or remove it.</summary>
        public bool Locked;
    }
}
