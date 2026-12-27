using Populous.Core.Identity;

namespace Populous.Data.Generation
{
    /// <summary>An entity placed by the generator: a definition at a Q16 cell position (plan F19.6 §3.3 stages 9-12).</summary>
    public readonly struct MapObject
    {
        /// <summary>An object.</summary>
        public MapObject(EntityKind kind, string definitionId, TribeId owner, GenPoint position, int heading)
        {
            Kind = kind;
            DefinitionId = definitionId;
            Owner = owner;
            Position = position;
            Heading = heading;
        }

        /// <summary>Unit, building or scenery.</summary>
        public EntityKind Kind { get; }

        /// <summary>The definition (tree-1, wild, stone-head …).</summary>
        public string DefinitionId { get; }

        /// <summary>The owner (neutral for trees, wild people and heads).</summary>
        public TribeId Owner { get; }

        /// <summary>Position, Q16 cells, wrapped.</summary>
        public GenPoint Position { get; }

        /// <summary>Heading in angle steps.</summary>
        public int Heading { get; }
    }
}
