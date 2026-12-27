using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Turns piece uses into ints (plan F10.1 step 2): resolves the piece, checks its family and every argument against the
    /// schema (type, range, choices, definition ids; unknown arguments are errors), applies defaults and writes one int per
    /// parameter into the pool. Errors are collected with their paths
    /// (<c>effects[3].phases[0].steps[1].args.strength: 9000 &gt; max 8192</c>).
    /// </summary>
    public sealed partial class PieceCompiler
    {
        private static readonly string[] ShapeNames = { "cell", "square", "disc", "line", "ring", "round", "spiral", "block" };
        private static readonly string[] CentreNames = { "target", "self", "origin", "target-entity", "target-cell" };
        private static readonly string[] PickNames = { "all", "nearest", "random", "farthest" };
        private static readonly string[] KindNames = { "units", "buildings", "scenery", "vehicles" };
        private static readonly string[] RelationNames = { "own", "enemy", "neutral", "wild", "ally", "any" };
        // A spiral counts cells (the plague's search walks 167), not rings.
        private const int MaxSpiralCells = 4096;

        private static readonly string[] StateNames = { "inside", "dying", "airborne", "ghost", "hidden", "shaman", "hypnotised", "carried", "fleeing", "in-building", "listening" };
        private static readonly string[] RoleNames = CopyOf(UnitRoleNames.All);

        private static readonly string[] SelectorKeys =
        {
            "shape", "centre", "size", "radius", "kinds", "relation", "roles", "notRoles", "notOwnRoles", "units", "notUnits", "require", "forbid", "status",
            "notStatus", "pick", "count", "friendlyCap", "seeHidden", "thrownDying", "footprint", "perCell", "occupants",
        };

        private readonly PieceRegistry _registry;
        private readonly GameDefinitions _definitions;
        private readonly List<string> _errors = new List<string>();
        private readonly Dictionary<string, Dictionary<string, int>> _sections = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

        /// <summary>A compiler over a frozen registry and the content's definitions.</summary>
        public PieceCompiler(PieceRegistry registry, GameDefinitions definitions, PieceTables tables)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            if (!registry.IsFrozen)
            {
                throw new ArgumentException("the piece registry must be frozen", nameof(registry));
            }

            _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            Tables = tables ?? throw new ArgumentNullException(nameof(tables));
            AddSection("units", definitions.Units, u => u.Id);
            AddSection("buildings", definitions.Buildings, b => b.Id);
            AddSection("scenery", definitions.Scenery, s => s.Id);
            AddSection("vehicles", definitions.Vehicles, v => v.Id);
            AddSection("spells", definitions.Spells, s => s.Id);
            AddSection("effects", definitions.Effects, e => e.Id);
            AddSection("statuses", definitions.Statuses, s => s.Id);
            AddSection("projectiles", definitions.Projectiles, p => p.Id);
            AddSection("deaths", definitions.Deaths, d => d.Id);
        }

        /// <summary>The tables written.</summary>
        public PieceTables Tables { get; }

        /// <summary>Errors so far.</summary>
        public IReadOnlyList<string> Errors => _errors;

        /// <summary>Adds an error.</summary>
        public void Error(string path, string problem) => _errors.Add(path + ": " + problem);

        /// <summary>Throws a <see cref="PieceCompileException"/> when there were errors.</summary>
        public void ThrowIfErrors()
        {
            if (_errors.Count > 0)
            {
                throw new PieceCompileException(_errors.ToArray());
            }
        }

        /// <summary>Index of a definition id in a section, or −1.</summary>
        public int IndexIn(string section, string id) =>
            id != null && _sections.TryGetValue(section, out Dictionary<string, int> ids) && ids.TryGetValue(id, out int index) ? index : -1;

        /// <summary>
        /// Compiles one use whose piece must be of <paramref name="family"/> (rewards also pass for actions). Returns
        /// <see cref="CompiledPiece.None"/> after recording an error.
        /// </summary>
        public CompiledPiece Compile(PieceUse use, string path, PieceFamily family, ParamScope scope = null) =>
            Compile(use, path, family, scope, false);

        private CompiledPiece Compile(PieceUse use, string path, PieceFamily family, ParamScope scope, bool inActionList)
        {
            if (use == null)
            {
                return CompiledPiece.None;
            }

            if (!_registry.TryGet(use.Piece, out int index))
            {
                Error(path + ".piece", "unknown piece \"" + use.Piece + "\"");
                return CompiledPiece.None;
            }

            PieceSchema schema = _registry.Schemas[index];
            bool familyFits = schema.Family == family || (family == PieceFamily.Action && schema.Family == PieceFamily.Reward);
            if (!familyFits)
            {
                Error(path + ".piece", "\"" + use.Piece + "\" is a " + schema.Family + " piece, a " + family + " is needed here");
                return CompiledPiece.None;
            }

            string argsPath = path + ".args";
            PieceArgs args = use.Args;
            for (int i = 0; i < args.Count; i++)
            {
                if (schema.IndexOf(args.Keys[i]) < 0)
                {
                    Error(argsPath + "." + args.Keys[i], "unknown argument of \"" + use.Piece + "\"");
                }
            }

            int count = schema.Params.Count;
            int offset = Tables.Pool.Reserve(count);
            for (int p = 0; p < count; p++)
            {
                PieceParam parameter = schema.Params[p];
                int value = Value(parameter, args.Get(parameter.Name), argsPath + "." + parameter.Name, scope, offset + p);
                Tables.Pool.Set(offset + p, value);
                if (inActionList && parameter.IsStepOnly && value != parameter.Default)
                {
                    Error(argsPath + "." + parameter.Name, "only an effect step can use it: an action list's state starts afresh each run");
                }
            }

            return new CompiledPiece(index, offset, count, schema.StateWords);
        }

        /// <summary>Compiles a list of action (or reward) uses; returns its list index, or −1 after an error.</summary>
        public int CompileActions(PieceArgs list, string path, ParamScope scope = null)
        {
            if (list == null || list.Kind != PieceArgsKind.List)
            {
                Error(path, "expected a list of piece uses");
                return -1;
            }

            var uses = new List<CompiledPiece>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                string itemPath = path + "[" + i + "]";
                PieceUse use = UseOf(list.Items[i], itemPath);
                if (use != null)
                {
                    CompiledPiece compiled = Compile(use, itemPath, PieceFamily.Action, scope, true);
                    if (compiled.IsSet)
                    {
                        uses.Add(compiled);
                    }
                }
            }

            return Tables.ActionLists.Add(uses);
        }

        /// <summary>Compiles a list of piece uses given as <see cref="PieceUse"/>s; returns its list index.</summary>
        public int CompileActions(IReadOnlyList<PieceUse> uses, string path, ParamScope scope = null)
        {
            var compiled = new List<CompiledPiece>(uses.Count);
            for (int i = 0; i < uses.Count; i++)
            {
                CompiledPiece piece = Compile(uses[i], path + "[" + i + "]", PieceFamily.Action, scope, true);
                if (piece.IsSet)
                {
                    compiled.Add(piece);
                }
            }

            return Tables.ActionLists.Add(compiled);
        }

        /// <summary>The bit mask of a list of tags (interned; at most 32 distinct tags in a match).</summary>
        public uint TagMask(IReadOnlyList<string> tags, string path)
        {
            uint mask = 0;
            foreach (string tag in tags)
            {
                int bit = Tables.Tags.Intern(tag);
                if (bit >= 32)
                {
                    Error(path, "more than 32 distinct tags in the content");
                    continue;
                }

                mask |= 1u << bit;
            }

            return mask;
        }

        /// <summary>Compiles a selector object; returns its index, or −1 after an error.</summary>
        public int CompileSelector(PieceArgs node, string path)
        {
            if (node == null || node.Kind != PieceArgsKind.Object)
            {
                Error(path, "expected a selector object");
                return -1;
            }

            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(SelectorKeys, node.Keys[i]) < 0)
                {
                    Error(path + "." + node.Keys[i], "unknown selector field");
                }
            }

            var spec = new SelectorSpec
            {
                Shape = (SelectorShape)ChoiceOf(node.Get("shape"), ShapeNames, 1, path + ".shape"),
                Centre = (SelectorCentre)ChoiceOf(node.Get("centre"), CentreNames, 0, path + ".centre"),
                Kinds = (EntityKindMask)FlagsOf(node.Get("kinds"), KindNames, 1, path + ".kinds"),
                Relation = RelationOf(node.Get("relation"), path + ".relation"),
                Roles = (uint)FlagsOf(node.Get("roles"), RoleNames, 0, path + ".roles"),
                NotRoles = (uint)FlagsOf(node.Get("notRoles"), RoleNames, 0, path + ".notRoles"),
                NotOwnRoles = (uint)FlagsOf(node.Get("notOwnRoles"), RoleNames, 0, path + ".notOwnRoles"),
                IncludeList = DefinitionList(node.Get("units"), "units", path + ".units"),
                ExcludeList = DefinitionList(node.Get("notUnits"), "units", path + ".notUnits"),
                Require = (UnitStateMask)FlagsOf(node.Get("require"), StateNames, 0, path + ".require"),
                Forbid = (UnitStateMask)FlagsOf(node.Get("forbid"), StateNames, 0, path + ".forbid"),
                RequireStatus = OptionalDefinition(node.Get("status"), "statuses", path + ".status"),
                ForbidStatus = OptionalDefinition(node.Get("notStatus"), "statuses", path + ".notStatus"),
                Pick = (SelectorPick)ChoiceOf(node.Get("pick"), PickNames, 0, path + ".pick"),
                Count = IntOf(node.Get("count"), 0, 0, 100000, path + ".count"),
                FriendlyCap = IntOf(node.Get("friendlyCap"), -1, -1, 100000, path + ".friendlyCap"),
                SeeHidden = BoolOf(node.Get("seeHidden"), false, path + ".seeHidden"),
                ThrownDying = BoolOf(node.Get("thrownDying"), false, path + ".thrownDying"),
                Footprint = BoolOf(node.Get("footprint"), false, path + ".footprint"),
                PerCell = BoolOf(node.Get("perCell"), false, path + ".perCell"),
                Occupants = BoolOf(node.Get("occupants"), false, path + ".occupants"),
            };
            PieceArgs radius = node.Get("radius");
            spec.Size = spec.Shape == SelectorShape.Disc
                ? IntOf(radius ?? node.Get("size"), 512, 0, 65536, path + ".radius")
                : IntOf(node.Get("size"), 1, 0, spec.Shape == SelectorShape.Spiral ? MaxSpiralCells : 128, path + ".size");
            if (spec.Shape != SelectorShape.Disc && radius != null)
            {
                Error(path + ".radius", "only a disc has a radius; use size (cells)");
            }

            return Tables.Selectors.Add(spec);
        }

        private void AddSection<T>(string section, IReadOnlyList<T> items, Func<T, string> idOf)
        {
            var ids = new Dictionary<string, int>(items.Count, StringComparer.Ordinal);
            for (int i = 0; i < items.Count; i++)
            {
                ids[idOf(items[i])] = i;
            }

            _sections[section] = ids;
        }
    }
}
