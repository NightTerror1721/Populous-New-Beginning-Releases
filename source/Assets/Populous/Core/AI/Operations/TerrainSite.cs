using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// A place fixed by the level or a script for a terrain use (plan F15.9b, design module <c>terrain</c>, part
    /// TerrainSite; Lua <c>ai.terrain:addSite{}</c>). When a tribe has sites for a use, its AI casts that use only there.
    /// </summary>
    public struct TerrainSite : IStateHashable
    {
        /// <summary>What it is for.</summary>
        public TerrainUse Use;

        /// <summary>Where the spell lands (a bridge: on the land it reaches).</summary>
        public WorldCoord Target;

        /// <summary>Whether <see cref="Cast"/> is set (otherwise the AI picks the spot).</summary>
        public bool HasCast;

        /// <summary>The cell the shaman casts from.</summary>
        public CellCoord Cast;

        /// <summary>The tribe whose routes it serves (<see cref="TribeId.Neutral"/>: any).</summary>
        public TribeId Tribe;

        /// <summary>Keep or Once.</summary>
        public TerrainSiteMode Mode;

        /// <summary>Level or script.</summary>
        public TerrainSiteOrigin Origin;

        /// <summary>A Once site that worked, or a removed one: never cast again.</summary>
        public bool Spent;

        /// <summary>No new plan for it before this tick (after a failed one).</summary>
        public long RetryTick;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Use);
            hasher.Add(Target.RawX);
            hasher.Add(Target.RawZ);
            hasher.Add(HasCast);
            hasher.Add(Cast.X);
            hasher.Add(Cast.Z);
            hasher.Add(Tribe.Raw);
            hasher.Add((int)Mode);
            hasher.Add((int)Origin);
            hasher.Add(Spent);
            hasher.Add(RetryTick);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Use);
            writer.Add(Target);
            writer.Add(HasCast);
            writer.Add(Cast);
            writer.Add(Tribe);
            writer.Add((byte)Mode);
            writer.Add((byte)Origin);
            writer.Add(Spent);
            writer.Add(RetryTick);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Use = (Populous.AI.Operations.TerrainUse)reader.ReadByte();
            Target = reader.ReadWorldCoord();
            HasCast = reader.ReadBool();
            Cast = reader.ReadCellCoord();
            Tribe = reader.ReadTribeId();
            Mode = (Populous.AI.Operations.TerrainSiteMode)reader.ReadByte();
            Origin = (Populous.AI.Operations.TerrainSiteOrigin)reader.ReadByte();
            Spent = reader.ReadBool();
            RetryTick = reader.ReadLong();
        }
    }
}
