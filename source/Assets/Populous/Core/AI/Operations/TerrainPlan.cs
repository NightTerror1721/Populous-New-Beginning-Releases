using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// One terrain plan of the Terrain manager (plan F15.9b): a cast that should make <see cref="Goal"/> reachable on
    /// foot from the base (a bridge), cut it off (a cut), trap an approach (a swamp) or level building land (a flatten), from
    /// charge to check.
    /// </summary>
    public struct TerrainPlan : IStateHashable
    {
        /// <summary>What it is for.</summary>
        public TerrainUse Use;

        /// <summary>Where it stands.</summary>
        public TerrainPlanPhase Phase;

        /// <summary>The spell.</summary>
        public int Spell;

        /// <summary>Where the spell lands.</summary>
        public WorldCoord Target;

        /// <summary>Whether she walks to <see cref="Spot"/> first (otherwise the simulation walks her into range).</summary>
        public bool HasSpot;

        /// <summary>The cell the shaman casts from.</summary>
        public CellCoord Spot;

        /// <summary>A bridge: what must be reachable on foot from the base afterwards; a cut: what must not be.</summary>
        public WorldCoord Goal;

        /// <summary>What the plan is about, by use (bridge: the goal's land mass; cut: the choke; swamp: the coarse cell; flatten:
        /// the building type); a failed own pick is not tried again soon.</summary>
        public int Key;

        /// <summary>The site it serves (−1: the AI's own pick; <see cref="TerrainModule.RouteSite"/>: a Military route).</summary>
        public int Site;

        /// <summary>The cast task while <see cref="TerrainPlanPhase.Casting"/>.</summary>
        public AiTaskId Task;

        /// <summary>The map analysis version at the cast.</summary>
        public int CastVersion;

        /// <summary>Casts tried so far.</summary>
        public int Tries;

        /// <summary>When it entered its phase.</summary>
        public long Since;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Use);
            hasher.Add((int)Phase);
            hasher.Add(Spell);
            hasher.Add(Target.RawX);
            hasher.Add(Target.RawZ);
            hasher.Add(HasSpot);
            hasher.Add(Spot.X);
            hasher.Add(Spot.Z);
            hasher.Add(Goal.RawX);
            hasher.Add(Goal.RawZ);
            hasher.Add(Key);
            hasher.Add(Site);
            hasher.Add(Task.Value);
            hasher.Add(CastVersion);
            hasher.Add(Tries);
            hasher.Add(Since);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Use);
            writer.Add((byte)Phase);
            writer.Add(Spell);
            writer.Add(Target);
            writer.Add(HasSpot);
            writer.Add(Spot);
            writer.Add(Goal);
            writer.Add(Key);
            writer.Add(Site);
            writer.Add(Task);
            writer.Add(CastVersion);
            writer.Add(Tries);
            writer.Add(Since);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Use = (Populous.AI.Operations.TerrainUse)reader.ReadByte();
            Phase = (Populous.AI.Operations.TerrainPlanPhase)reader.ReadByte();
            Spell = reader.ReadInt();
            Target = reader.ReadWorldCoord();
            HasSpot = reader.ReadBool();
            Spot = reader.ReadCellCoord();
            Goal = reader.ReadWorldCoord();
            Key = reader.ReadInt();
            Site = reader.ReadInt();
            Task = reader.ReadAiTaskId();
            CastVersion = reader.ReadInt();
            Tries = reader.ReadInt();
            Since = reader.ReadLong();
        }
    }
}
