using System;

namespace Populous.Data.Definitions
{
    /// <summary>A kind of scenery (trees, rocks, heads…).</summary>
    public sealed class SceneryDefinition : IEquatable<SceneryDefinition>
    {
        private static readonly string[] RoleNames = { "tree", "pile", "edible", "stare-target", "blocks-building", "worship-site", "fire", "burnable", "blocks-walking", "level-ground", "unpickable" };

        /// <summary>
        /// A scenery definition (<paramref name="roles"/> null = from the id, <see cref="RolesFor"/>; a null wood field =
        /// from the roles: trees wood / 100 units, growth 2, dormant 4,000 turns; plants and piles 1 unit); <paramref name="faces"/>
        /// = the faces of its breakable look, or null; a null sinking field = from the id (<see cref="SinkingFor"/>);
        /// <paramref name="worship"/> null = the original's for the id (<see cref="WorshipSiteDefinition.For"/>), kept only for worship sites.
        /// </summary>
        /// <exception cref="ArgumentException">Invalid id or a negative value.</exception>
        public SceneryDefinition(string id, int wood, SceneryRoles? roles = null, int? woodUnits = null, int? woodGrowth = null,
            int? dormantTurns = null, int? mapShadow = null, BuildingFaceSet faces = null, bool? sinks = null, int? sinkRate = null,
            int? sinkDepth = null, WorshipSiteDefinition worship = null, int? height = null)
        {
            Height = DefinitionId.NotNegative(height ?? 0, id, "height");
            (bool Sinks, int Rate, int Depth) sinking = SinkingFor(id);
            Sinks = sinks ?? sinking.Sinks;
            SinkRate = DefinitionId.NotNegative(sinkRate ?? sinking.Rate, id, "sinkRate");
            SinkDepth = DefinitionId.NotNegative(sinkDepth ?? sinking.Depth, id, "sinkDepth");
            Faces = faces;
            MapShadow = Math.Min(BuildingDefinition.MaxMapShadow, DefinitionId.NotNegative(mapShadow ?? 0, id, "mapShadow"));
            Id = DefinitionId.Require(id, "scenery");
            Wood = DefinitionId.NotNegative(wood, id, "wood");
            Roles = roles ?? RolesFor(Id, Wood);
            Worship = (Roles & SceneryRoles.WorshipSite) == 0 ? null : worship ?? WorshipSiteDefinition.For(Id) ?? WorshipSiteDefinition.Original;
            bool tree = (Roles & SceneryRoles.Tree) != 0;
            int units = tree ? Math.Max(1, Wood / 100) : (Roles & (SceneryRoles.Edible | SceneryRoles.Pile)) != 0 ? 1 : 0;
            WoodUnits = DefinitionId.NotNegative(woodUnits ?? units, id, "woodUnits");
            WoodGrowth = DefinitionId.NotNegative(woodGrowth ?? (tree ? 2 : 0), id, "woodGrowth");
            DormantTurns = DefinitionId.NotNegative(dormantTurns ?? (tree ? 4000 : 0), id, "dormantTurns");
        }

        /// <summary>Wood units when fully grown (1 = one original load of 100; plan F8, D17).</summary>
        public int WoodUnits { get; }

        /// <summary>Growth points a living tree below its units gains per growth step (constant.dat TREE*_WOOD_GROW).</summary>
        public int WoodGrowth { get; }

        /// <summary>Turns before a tree taken down to 0 grows back (0 = never; the original's dormant tree).</summary>
        public int DormantTurns { get; }

        /// <summary>
        /// Ground shadow added to its cell (stone heads, totems 6; plants, fire, pillars, rocks 4; wood piles 2).
        /// </summary>
        public int MapShadow { get; }

        /// <summary>Top of its model above its point (height units; see BuildingDefinition.Height): flyers keep clear of it. 0 = unknown.</summary>
        public int Height { get; }

        /// <summary>
        /// The faces of its breakable look, as <c>break-faces</c> blows them off (the gargoyle, the statue that wakes an angel:
        /// object 0x9d), or null when it does not break. Offsets unused: a scenery's model stands on its point.
        /// </summary>
        public BuildingFaceSet Faces { get; }

        /// <summary>
        /// Whether it sinks once its point is under the sea (state 2).
        /// </summary>
        public bool Sinks { get; }

        /// <summary>Units it goes down per turn while sinking (the type's DrownRate, negated; 0 = gone at once).</summary>
        public int SinkRate { get; }

        /// <summary>How far below the ground it goes before it is gone (the type's DrownAlt, negated).</summary>
        public int SinkDepth { get; }

        /// <summary>How people worship here (plan F12.5): set exactly when the scenery has the worship-site role.</summary>
        public WorshipSiteDefinition Worship { get; }

        /// <summary>Stable id ("tree-1" … "tree-6"…).</summary>
        public string Id { get; }

        /// <summary>Wood a fully grown tree holds in the original's amounts (400 = 4 units); 0 when it is not a tree.</summary>
        public int Wood { get; }

        /// <summary>What people may do with it (plan F8.4).</summary>
        public SceneryRoles Roles { get; }

        /// <summary>
        /// The original's roles by id, for files without them: trees ("tree-…" with wood) are trees and edible, plants
        /// ("plant-…") edible, the wood pile a pile, the stone head a stare target; the stone head, pillar, portal, island,
        /// bridge and top / sub scenery block building (rocks do not); the stone head and its looks block walking (the portal
        /// has it too).
        /// </summary>
        public static SceneryRoles RolesFor(string id, int wood)
        {
            if (id == null)
            {
                return SceneryRoles.None;
            }

            if (id.StartsWith("tree-", StringComparison.Ordinal) && wood > 0)
            {
                return SceneryRoles.Tree | SceneryRoles.Edible | SceneryRoles.Burnable;
            }

            if (id.StartsWith("plant-", StringComparison.Ordinal))
            {
                return SceneryRoles.Edible | SceneryRoles.Burnable;
            }

            switch (id)
            {
                case "wood-pile":
                    return SceneryRoles.Pile | SceneryRoles.Burnable;
                case "fire":
                    return SceneryRoles.Fire;
                case "stone-head":
                case "stone-head-146":
                case "stone-head-147":
                case "totem-pole":
                case "obelisk":
                case "gargoyle":
                    return SceneryRoles.StareTarget | SceneryRoles.BlocksBuilding | SceneryRoles.WorshipSite | SceneryRoles.BlocksWalking
                        | SceneryRoles.LevelGround;
                case "pillar":
                    return SceneryRoles.BlocksBuilding | SceneryRoles.Unpickable;
                case "portal":
                case "island":
                case "bridge":
                case "top-scenery":
                case "sub-scenery":
                    return SceneryRoles.BlocksBuilding;
                default:
                    return SceneryRoles.None;
            }
        }

        /// <summary>
        /// The original's sinking by id, for files without it (the original scenery types, DrownRate / DrownAlt): trees, the
        /// portal and the top / sub scenery 16 a turn to 500 deep, plants 16 to 192, rocks 64 to 192, the wood pile at once;
        /// the stone head and its looks, fire, pillar, island, bridge and dormant tree never sink.
        /// </summary>
        public static (bool Sinks, int Rate, int Depth) SinkingFor(string id)
        {
            if (id == null)
            {
                return (false, 0, 0);
            }

            if (id.StartsWith("tree-", StringComparison.Ordinal))
            {
                return (true, 16, 500);
            }

            if (id.StartsWith("plant-", StringComparison.Ordinal))
            {
                return (true, 16, 192);
            }

            switch (id)
            {
                case "portal":
                case "top-scenery":
                case "sub-scenery":
                    return (true, 16, 500);
                case "rock":
                    return (true, 64, 192);
                case "wood-pile":
                    return (true, 0, 0);
                default:
                    return (false, 0, 0);
            }
        }

        /// <summary>The file names of <paramref name="roles"/>, in flag order.</summary>
        public static string[] RoleNamesOf(SceneryRoles roles)
        {
            int count = 0;
            for (int i = 0; i < RoleNames.Length; i++)
            {
                count += ((int)roles & (1 << i)) != 0 ? 1 : 0;
            }

            var names = new string[count];
            int n = 0;
            for (int i = 0; i < RoleNames.Length; i++)
            {
                if (((int)roles & (1 << i)) != 0)
                {
                    names[n++] = RoleNames[i];
                }
            }

            return names;
        }

        /// <summary>The role of a file name.</summary>
        /// <exception cref="ArgumentException">An unknown name.</exception>
        public static SceneryRoles ParseRole(string name)
        {
            int index = Array.IndexOf(RoleNames, name);
            if (index < 0)
            {
                throw new ArgumentException("unknown scenery role \"" + name + "\"");
            }

            return (SceneryRoles)(1 << index);
        }

        /// <inheritdoc />
        public bool Equals(SceneryDefinition other) => other != null && Id == other.Id && Wood == other.Wood && Roles == other.Roles
            && WoodUnits == other.WoodUnits && WoodGrowth == other.WoodGrowth && DormantTurns == other.DormantTurns
            && MapShadow == other.MapShadow && Equals(Faces, other.Faces) && Sinks == other.Sinks && SinkRate == other.SinkRate
            && SinkDepth == other.SinkDepth && Equals(Worship, other.Worship) && Height == other.Height;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SceneryDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "scenery " + Id;
    }
}
