using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Entities
{
    /// <summary>A tree, rock, stone head or other scenery: plain data in the scenery pool.</summary>
    public struct SceneryData
    {
        /// <summary>Where it stands.</summary>
        public EntityTransform Transform;

        /// <summary>Its scenery definition.</summary>
        public DefinitionIndex Definition;

        /// <summary>Its owner (usually <see cref="TribeId.Neutral"/>; a stone head can belong to a tribe).</summary>
        public TribeId Owner;

        /// <summary>Which look of the definition (stone head look, sub-model…).</summary>
        public int Variant;

        /// <summary>Wood units it holds (plan F8, D17); starts at the definition's units.</summary>
        public int Wood;

        /// <summary>Growth points toward the next wood unit (<c>behaviour.wood.pointsPerUnit</c> make one).</summary>
        public int Growth;

        /// <summary>Carriers heading to it for wood.</summary>
        public int Reserved;

        /// <summary>Turns lived (wood piles vanish after <c>pileLifetimeTurns</c>).</summary>
        public int Age;

        /// <summary>
        /// How it is being broken (<c>break-faces</c>): <see cref="SceneryBreak.Whole"/>, its breakable look (the object byte
        /// +6 = 10) or done (the object byte +6 = 5). For the view.
        /// </summary>
        public byte Break;

        /// <summary>The stage it is broken down to while breaking (in the original: 4 whole … 0), for the view.</summary>
        public sbyte BreakStage;

        /// <summary>
        /// True while it sinks into the sea (the scenery's state 2; <see cref="Terrain.ScenerySinking"/>): it goes down its
        /// definition's rate a turn, tipping toward the sea, and is gone at its depth below the ground.
        /// </summary>
        public bool Sinking;

        /// <summary>Its tilt forward (+Z), 0 … 2,047 steps a turn (for the view).</summary>
        public short Pitch;

        /// <summary>Its tilt sideways (+X), like <see cref="Pitch"/>.</summary>
        public short Roll;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Transform.WriteState(writer);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Variant);
            writer.Add(Wood);
            writer.Add(Growth);
            writer.Add(Reserved);
            writer.Add(Age);
            writer.Add(Break);
            writer.Add((byte)BreakStage);
            writer.Add(Sinking);
            writer.Add((ushort)Pitch);
            writer.Add((ushort)Roll);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Transform.ReadState(reader);
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Variant = reader.ReadInt();
            Wood = reader.ReadInt();
            Growth = reader.ReadInt();
            Reserved = reader.ReadInt();
            Age = reader.ReadInt();
            Break = reader.ReadByte();
            BreakStage = (sbyte)reader.ReadByte();
            Sinking = reader.ReadBool();
            Pitch = (short)reader.ReadUShort();
            Roll = (short)reader.ReadUShort();
        }
    }
}
