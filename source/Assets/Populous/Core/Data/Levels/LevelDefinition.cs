using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Scripts;
using Populous.Data.Worlds;

namespace Populous.Data.Levels
{
    /// <summary>
    /// A level in our own format, independent of the original files: terrain, tribes in play, starting objects,
    /// availability, rules, features and scripts. Works for 64, 128 and 256 maps and 2 … <see cref="TribeId.MaxTribes"/>
    /// tribes. Immutable; the constructor validates everything, so a built level is always consistent.
    /// </summary>
    public sealed class LevelDefinition
    {
        /// <summary>World units per cell side.</summary>
        public const int UnitsPerCell = 512;

        /// <summary>Fewest tribes a level can have in play.</summary>
        public const int MinTribes = 2;

        private readonly LevelTribe[] _tribes;
        private readonly CellCoord[] _noAccess;
        private readonly LevelPlacement[] _placements;
        private readonly CellCoord?[] _markers;
        private readonly LevelTrigger[] _triggers;
        private readonly ScriptRef[] _scripts;

        /// <summary>Builds and validates a level. Lists are copied.</summary>
        /// <exception cref="ArgumentException">Any inconsistency; the message names it.</exception>
        public LevelDefinition(string id, string name, string description, string world, TimeBase timeBase, TerrainHeights heights,
            IReadOnlyList<LevelTribe> tribes, CameraStart camera, IReadOnlyList<CellCoord> noAccessCells,
            IReadOnlyList<LevelPlacement> placements, IReadOnlyList<CellCoord?> markers, LevelAvailability availability,
            LevelRules rules, IReadOnlyList<LevelTrigger> triggers,
            IReadOnlyList<ScriptRef> scripts, LevelSource source, string modelSet = null)
        {
            if (!IsValidId(id))
            {
                throw new ArgumentException("invalid level id \"" + id + "\" (lower-case letters, digits and '-')", nameof(id));
            }

            if (!WorldIds.IsValid(world))
            {
                throw new ArgumentException("invalid world id \"" + world + "\" (\"<namespace>/<name>\", e.g. \"original/<name>\")", nameof(world));
            }

            if (!timeBase.IsValid)
            {
                throw new ArgumentException("a level needs a time base", nameof(timeBase));
            }

            Heights = heights ?? throw new ArgumentNullException(nameof(heights));
            TimeBase = timeBase;
            int side = heights.Side;
            Id = id;
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            World = world;
            Availability = availability ?? LevelAvailability.Empty;
            Rules = rules;
            Source = source.Kind == null ? new LevelSource(LevelSource.AuthoredKind, string.Empty) : source;
            if (!string.IsNullOrEmpty(modelSet) && !WorldIds.IsValid(modelSet))
            {
                throw new ArgumentException("invalid model set id \"" + modelSet + "\" (\"<namespace>/<name>\")", nameof(modelSet));
            }

            ModelSet = string.IsNullOrEmpty(modelSet) ? null : modelSet;

            _tribes = CopyTribes(tribes);
            uint inPlay = 0;
            for (int i = 0; i < _tribes.Length; i++)
            {
                inPlay |= 1u << _tribes[i].Id.Index;
            }

            for (int i = 0; i < _tribes.Length; i++)
            {
                LevelTribe tribe = _tribes[i];
                if ((tribe.AllianceMask & ~inPlay) != 0)
                {
                    throw new ArgumentException(tribe.Id + " is allied with a tribe that is not in play", nameof(tribes));
                }

                CheckInside(tribe.StartPosition, side, tribe.Id + " start position");
            }

            if (camera.Cell.HasValue)
            {
                CheckCell(camera.Cell.Value, side, "camera cell");
            }

            Camera = camera;

            _noAccess = CopyCells(noAccessCells, side, "no-access cell");
            _placements = new LevelPlacement[placements?.Count ?? 0];
            for (int i = 0; i < _placements.Length; i++)
            {
                LevelPlacement placement = placements[i];
                if (placement.Kind == EntityKind.None || placement.DefinitionId == null)
                {
                    throw new ArgumentException("placement " + i + " is empty", nameof(placements));
                }

                CheckInside(placement.Position, side, "placement " + i);
                if (placement.Target.HasValue)
                {
                    CheckInside(placement.Target.Value, side, "target of placement " + i);
                }

                CheckOwner(placement.Owner, inPlay, "placement " + i);
                _placements[i] = placement;
            }

            _markers = new CellCoord?[markers?.Count ?? 0];
            for (int i = 0; i < _markers.Length; i++)
            {
                if (markers[i].HasValue)
                {
                    CheckCell(markers[i].Value, side, "marker " + i);
                }

                _markers[i] = markers[i];
            }

            _triggers = new LevelTrigger[triggers?.Count ?? 0];
            for (int i = 0; i < _triggers.Length; i++)
            {
                LevelTrigger trigger = triggers[i] ?? throw new ArgumentException("trigger " + i + " is null", nameof(triggers));
                CheckInside(trigger.Position, side, "trigger " + i);
                CheckOwner(trigger.Owner, inPlay, "trigger " + i);
                _triggers[i] = trigger;
            }

            for (int i = 0; i < _triggers.Length; i++)
            {
                if (_triggers[i].Site >= _placements.Length)
                {
                    throw new ArgumentException("trigger " + i + " names site placement " + _triggers[i].Site + ", which does not exist", nameof(triggers));
                }

                for (int j = 0; j < _triggers[i].Links.Count; j++)
                {
                    LevelElementRef link = _triggers[i].Links[j];
                    int count = link.Kind == LevelElementKind.Placement ? _placements.Length
                        : link.Kind == LevelElementKind.Trigger ? _triggers.Length : 0;
                    if (link.Index >= count)
                    {
                        throw new ArgumentException("trigger " + i + " links " + link + ", which does not exist", nameof(triggers));
                    }
                }
            }

            _scripts = new ScriptRef[scripts?.Count ?? 0];
            for (int i = 0; i < _scripts.Length; i++)
            {
                if (scripts[i].IsNone)
                {
                    throw new ArgumentException("level script " + i + " is empty", nameof(scripts));
                }

                _scripts[i] = scripts[i];
            }
        }

        /// <summary>File-safe id, e.g. "campaign-01".</summary>
        public string Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>Description; may be "".</summary>
        public string Description { get; }

        /// <summary>Id of the world the level is played on, e.g. "original/&lt;name&gt;" (<see cref="WorldIds"/>); selects the world asset (palette, terrain tables, sky).</summary>
        public string World { get; }

        /// <summary>
        /// Id of the model set its entities are drawn with (models.json, e.g. "original/bank-6"), or null for the default
        /// set. Presentation only: the simulation never reads it. The original's levels pick an object bank (header +97).
        /// </summary>
        public string ModelSet { get; }

        /// <summary>Time units per second of the times in this file (triggers…); the original's levels use 12.</summary>
        public TimeBase TimeBase { get; }

        /// <summary>Terrain; its size is the map size.</summary>
        public TerrainHeights Heights { get; }

        /// <summary>Map size.</summary>
        public MapSize Size => Heights.Size;

        /// <summary>The tribes in play: 2 … MaxTribes, unique ids, in id order.</summary>
        public IReadOnlyList<LevelTribe> Tribes => _tribes;

        /// <summary>Where the camera starts.</summary>
        public CameraStart Camera { get; }

        /// <summary>Cells no unit may enter or build on (the original's no-access layer), sorted by z then x.</summary>
        public IReadOnlyList<CellCoord> NoAccessCells => _noAccess;

        /// <summary>Starting objects.</summary>
        public IReadOnlyList<LevelPlacement> Placements => _placements;

        /// <summary>Script markers, index = marker number; null for a marker that is not set.</summary>
        public IReadOnlyList<CellCoord?> Markers => _markers;

        /// <summary>What every tribe can cast and build at the start.</summary>
        public LevelAvailability Availability { get; }

        /// <summary>Level options.</summary>
        public LevelRules Rules { get; }

        /// <summary>
        /// Whether <paramref name="tribe"/> starts with the whole map explored (<see cref="LevelRules.HumanShamanSeesAll"/>: the
        /// human seat). Decided here, from the level's data, so the simulation never asks who controls a tribe (plan F13.12).
        /// </summary>
        public bool StartsWithMapExplored(LevelTribe tribe) =>
            tribe != null && (Rules & LevelRules.HumanShamanSeesAll) != 0 && tribe.Control == TribeControl.Human;

        /// <summary>Triggers.</summary>
        public IReadOnlyList<LevelTrigger> Triggers => _triggers;

        /// <summary>Global level scripts, run in list order (ARCHITECTURE §3.11).</summary>
        public IReadOnlyList<ScriptRef> Scripts => _scripts;

        /// <summary>Provenance; never read by the game.</summary>
        public LevelSource Source { get; }

        /// <summary>A copy of this level with <paramref name="availability"/> instead of its own.</summary>
        public LevelDefinition WithAvailability(LevelAvailability availability) =>
            new LevelDefinition(Id, Name, Description, World, TimeBase, Heights, _tribes, Camera, _noAccess, _placements, _markers,
                availability, Rules, _triggers, _scripts, Source, ModelSet);

        /// <summary>The tribe with that id, or null when it is not in play.</summary>
        public LevelTribe FindTribe(TribeId id)
        {
            for (int i = 0; i < _tribes.Length; i++)
            {
                if (_tribes[i].Id == id)
                {
                    return _tribes[i];
                }
            }

            return null;
        }

        /// <summary>True for 1 … 64 characters of lower-case letters, digits and '-'.</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64)
            {
                return false;
            }

            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                {
                    return false;
                }
            }

            return true;
        }

        private static LevelTribe[] CopyTribes(IReadOnlyList<LevelTribe> tribes)
        {
            int count = tribes?.Count ?? 0;
            if (count < MinTribes || count > TribeId.MaxTribes)
            {
                throw new ArgumentException("a level has " + MinTribes + " … " + TribeId.MaxTribes + " tribes in play, got " + count, nameof(tribes));
            }

            var copy = new LevelTribe[count];
            for (int i = 0; i < count; i++)
            {
                copy[i] = tribes[i] ?? throw new ArgumentException("tribe " + i + " is null", nameof(tribes));
                for (int j = 0; j < i; j++)
                {
                    if (copy[j].Id == copy[i].Id)
                    {
                        throw new ArgumentException(copy[i].Id + " is listed twice", nameof(tribes));
                    }
                }
            }

            Array.Sort(copy, (a, b) => a.Id.Raw.CompareTo(b.Id.Raw));
            return copy;
        }

        private static CellCoord[] CopyCells(IReadOnlyList<CellCoord> cells, int side, string what)
        {
            if (cells == null || cells.Count == 0)
            {
                return Array.Empty<CellCoord>();
            }

            var copy = new CellCoord[cells.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                CheckCell(cells[i], side, what + " " + i);
                copy[i] = cells[i];
            }

            Array.Sort(copy, (a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
            for (int i = 1; i < copy.Length; i++)
            {
                if (copy[i] == copy[i - 1])
                {
                    throw new ArgumentException(what + " " + copy[i] + " is listed twice");
                }
            }

            return copy;
        }

        private static void CheckOwner(TribeId owner, uint inPlay, string what)
        {
            if (!owner.IsNeutral && (inPlay & (1u << owner.Index)) == 0)
            {
                throw new ArgumentException(what + " is owned by " + owner + ", which is not in play");
            }
        }

        private static void CheckCell(CellCoord cell, int side, string what)
        {
            if ((uint)cell.X >= (uint)side || (uint)cell.Z >= (uint)side)
            {
                throw new ArgumentException(what + " " + cell + " is outside the " + side + " × " + side + " map");
            }
        }

        private static void CheckInside(WorldCoord position, int side, string what)
        {
            int limit = side * UnitsPerCell * WorldCoord.SubUnitsPerUnit;
            if ((uint)position.RawX >= (uint)limit || (uint)position.RawZ >= (uint)limit)
            {
                throw new ArgumentException(what + " " + position + " is outside the " + side + " × " + side + " map");
            }
        }
    }
}
