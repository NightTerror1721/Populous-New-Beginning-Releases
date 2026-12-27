using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>
    /// A starting object: which definition, whose, where, facing where, plus a model-specific variant, an optional
    /// target position (effects aimed at a place) and an optional element script.
    /// </summary>
    public readonly struct LevelPlacement : IEquatable<LevelPlacement>
    {
        /// <summary>A placement.</summary>
        /// <exception cref="ArgumentException">No kind, an empty definition id, or a negative variant.</exception>
        public LevelPlacement(EntityKind kind, string definitionId, TribeId owner, WorldCoord position, Angle heading, int variant,
            WorldCoord? target, ScriptRef script)
        {
            if (kind == EntityKind.None)
            {
                throw new ArgumentException("a placement needs an entity kind", nameof(kind));
            }

            if (string.IsNullOrEmpty(definitionId))
            {
                throw new ArgumentException("a placement needs a definition id", nameof(definitionId));
            }

            if (variant < 0)
            {
                throw new ArgumentException("variant must be 0 or more", nameof(variant));
            }

            Kind = kind;
            DefinitionId = definitionId;
            Owner = owner;
            Position = position;
            Heading = heading;
            Variant = variant;
            Target = target;
            Script = script;
        }

        /// <summary>Kind of entity created.</summary>
        public EntityKind Kind { get; }

        /// <summary>Definition id, e.g. "brave", "hut", "tree-1".</summary>
        public string DefinitionId { get; }

        /// <summary>Owner: a tribe in play or Neutral.</summary>
        public TribeId Owner { get; }

        /// <summary>Position in world coordinates.</summary>
        public WorldCoord Position { get; }

        /// <summary>Facing.</summary>
        public Angle Heading { get; }

        /// <summary>Model-specific variant (a stone head's look, the sub-model of level scenery…); 0 when unused.</summary>
        public int Variant { get; }

        /// <summary>Target position of an effect aimed at a place (lightning bolt, land bridge); null when none.</summary>
        public WorldCoord? Target { get; }

        /// <summary>Element script with the hooks of its kind (ARCHITECTURE §3.11); <see cref="ScriptRef.None"/> when none.</summary>
        public ScriptRef Script { get; }

        /// <inheritdoc />
        public bool Equals(LevelPlacement other) =>
            Kind == other.Kind && string.Equals(DefinitionId, other.DefinitionId, StringComparison.Ordinal) && Owner == other.Owner
            && Position == other.Position && Heading == other.Heading && Variant == other.Variant && Target == other.Target
            && Script == other.Script;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is LevelPlacement other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Position.GetHashCode() ^ ((int)Kind << 24);
    }
}
