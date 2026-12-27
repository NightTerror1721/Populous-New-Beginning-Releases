using Populous.AI.Squads;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// What a script asks of an attack (Lua <c>ai:attack</c>, F15.18+): the enemy, where (a building or person, a point, or by
    /// default their base as the tribe knows it), the doctrine and the most people. The wave goes on foot with the free
    /// soldiers the AI would take, now, whatever the wave interval says.
    /// </summary>
    public struct AiAttackSpec
    {
        /// <summary>The tribe attacked.</summary>
        public TribeId Enemy;

        /// <summary>A building or person of the enemy to go for; none = <see cref="At"/> or their base.</summary>
        public EntityId Target;

        /// <summary>The point to go for when <see cref="HasPoint"/> and no <see cref="Target"/>.</summary>
        public WorldCoord At;

        /// <summary>Whether <see cref="At"/> is set.</summary>
        public bool HasPoint;

        /// <summary>Assault, Raid (harass: no retreat, building to building) or Finish (sweeps a beaten tribe's base).</summary>
        public SquadRole Doctrine;

        /// <summary>Most people (0 = the AI's band).</summary>
        public int Size;
    }
}
