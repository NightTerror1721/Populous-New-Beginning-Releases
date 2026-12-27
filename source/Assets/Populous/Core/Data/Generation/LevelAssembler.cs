using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Turns a finished context into an ordinary <see cref="LevelDefinition"/>, shifted by a seeded view origin (stream
    /// "view"): heights, one computer tribe per start with a shaman, <see cref="BravesPerTribe"/> braves and a hut, the
    /// generated objects, and a worship trigger per stone head built only from existing pieces (worship →
    /// give-rewards [spell-charges]).
    /// </summary>
    public static class LevelAssembler
    {
        /// <summary>Braves each tribe starts with (the map's own start troops).</summary>
        public const int BravesPerTribe = 8;

        /// <summary>The level source kind of generated maps.</summary>
        public const string SourceKind = "procedural";

        /// <summary>Every building of the base game.</summary>
        public static readonly string[] Buildings =
        {
            "balloon-hut", "boathouse", "firewarrior-training", "hut", "spy-training", "temple", "tower", "warrior-training",
        };

        /// <summary>Every spell of the base game but the three specials.</summary>
        public static readonly string[] Spells =
        {
            "angel-of-death", "blast", "convert", "earthquake", "erosion", "firestorm", "flatten", "ghost-army", "hypnotism",
            "insect-plague", "invisibility", "land-bridge", "lightning", "shield", "swamp", "volcano", "whirlwind",
        };

        /// <summary>Builds the level of <paramref name="context"/> drawn with <paramref name="world"/>.</summary>
        public static LevelDefinition Build(MapGenContext context, string world, out CellCoord viewOrigin)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            int side = context.Side;
            StageRandom view = context.StageRng("view");
            int ox = view.NextInt(side);
            int oz = view.NextInt(side);
            viewOrigin = new CellCoord(ox, oz);
            var heights = new ushort[context.Cells];
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int h = context.Land[(z * side) + x] != 0 ? context.Height[(z * side) + x] : 0;
                    heights[(TorusMath.Wrap(z + oz, side) * side) + TorusMath.Wrap(x + ox, side)] = (ushort)Fx.Clamp(h, 0, TerrainHeights.MaxHeight);
                }
            }

            var ground = new TerrainHeights(context.Spec.Size, heights);
            byte[] taken = Taken(context, ox, oz);
            var placements = new List<LevelPlacement>();
            var tribes = new LevelTribe[context.Starts.Count];
            var starts = new CellCoord[tribes.Length];
            var troops = new List<LevelPlacement>[tribes.Length];
            for (int s = 0; s < tribes.Length; s++)
            {
                var tribe = TribeId.FromRaw(s + 1);
                CellCoord start = Shift(context.Starts[s].CellX, context.Starts[s].CellZ, ox, oz, side);
                starts[s] = start;
                tribes[s] = new LevelTribe(tribe, TribeControl.Computer, CellCentre(start), null, 1u << tribe.Index);
                troops[s] = StartTroops(context, s, tribe, start, ground);
                foreach (LevelPlacement unit in troops[s])
                {
                    StartBase.Mark(taken, side, CellOf(unit.Position));
                }
            }

            // Every tribe's people first: no hut goes over those of another.
            var huts = new StartHuts(context, viewOrigin, ground, taken);
            for (int s = 0; s < tribes.Length; s++)
            {
                placements.AddRange(troops[s]);
                huts.Place(s, tribes[s].Id, starts[s], placements);
            }

            int first = placements.Count;
            for (int o = 0; o < context.Objects.Count; o++)
            {
                MapObject item = context.Objects[o];
                placements.Add(new LevelPlacement(item.Kind, item.DefinitionId, item.Owner, PositionOf(item, ox, oz, side),
                    Angle.FromSteps(item.Heading), 0, null, ScriptRef.None));
            }

            ground = huts.Ground;
            StartClearing.Clear(placements, ground, starts, null);
            var triggers = new List<LevelTrigger>(context.Heads.Count);
            for (int h = 0; h < context.Heads.Count; h++)
            {
                StoneHead head = context.Heads[h];
                int site = first + head.ObjectIndex;
                triggers.Add(HeadTrigger(placements[site].Position, site, head.Reward));
            }

            ProceduralMapSpec spec = context.Spec;
            string id = "procedural-" + context.Type.Id + "-" + side + "-" + tribes.Length + "-" + spec.Seed;
            string name = context.Type.Id + " " + side + " x" + tribes.Length;
            CellCoord camera = Shift(context.Starts[0].CellX, context.Starts[0].CellZ, ox, oz, side);
            return new LevelDefinition(id, name, "Procedural map (plan F19.6), seed " + spec.Seed, world, TimeBase.Original,
                ground, tribes, new CameraStart(camera, null), null, placements, null,
                new LevelAvailability(Spells, Buildings), LevelRules.None, triggers, null,
                new LevelSource(SourceKind, context.Type.Id + "/" + side + "/" + tribes.Length + "/" + spec.Seed + "/" + context.Seed));
        }

        /// <summary>
        /// The worship trigger of a head: worship {person, peopleForFullRate P, needed seconds × 3} → give-rewards
        /// [spell-charges {spell, charges}], gated to the reward's uses.
        /// </summary>
        public static LevelTrigger HeadTrigger(WorldCoord position, int site, HeadReward head)
        {
            var worship = new PieceUse("worship", PieceArgs.ObjectOf(
                ("who", PieceArgs.Of("person")),
                ("peopleForFullRate", PieceArgs.Of(head.People)),
                ("needed", PieceArgs.Of(head.Needed))));
            var reward = PieceArgs.ObjectOf(
                ("piece", PieceArgs.Of("spell-charges")),
                ("args", PieceArgs.ObjectOf(("spell", PieceArgs.Of(head.Spell)), ("charges", PieceArgs.Of(head.Charges)))));
            int uses = head.Uses;
            var give = new PieceUse("give-rewards", PieceArgs.ObjectOf(("rewards", PieceArgs.ListOf(reward))));
            return new LevelTrigger(position, TribeId.FromRaw(1), 1, ConditionMode.All, new[] { worship }, new TriggerGates(uses, 0, 1),
                new[] { give }, null, LinkOwner.Template, ScriptRef.None, site);
        }

        private static List<LevelPlacement> StartTroops(MapGenContext context, int seat, TribeId tribe, CellCoord start, TerrainHeights ground)
        {
            var placements = new List<LevelPlacement>(BravesPerTribe + 1);
            int side = context.Side;
            StageRandom random = context.StageRng("troops/" + seat);
            placements.Add(Unit("shaman", tribe, start, random));
            List<CellCoord> cells = StartFormation.Cells(start, side, BravesPerTribe, random, cell => StartBase.IsLand(ground, cell));
            for (int b = 0; b < BravesPerTribe; b++)
            {
                placements.Add(Unit("brave", tribe, cells.Count > 0 ? cells[b % cells.Count] : start, random));
            }

            return placements;
        }

        // The cells of the map's objects a start hut may not take: heads and wild people. Trees and plants are moved off it
        // afterwards (StartClearing).
        private static byte[] Taken(MapGenContext context, int ox, int oz)
        {
            int side = context.Side;
            var taken = new byte[context.Cells];
            for (int o = 0; o < context.Objects.Count; o++)
            {
                MapObject item = context.Objects[o];
                if (!StartClearing.IsPlant(item.Kind, item.DefinitionId))
                {
                    StartBase.Mark(taken, side, CellOf(PositionOf(item, ox, oz, side)));
                }
            }

            return taken;
        }

        private static CellCoord CellOf(WorldCoord p) =>
            new CellCoord(p.UnitsX / MapMetrics.UnitsPerCell, p.UnitsZ / MapMetrics.UnitsPerCell);

        private static LevelPlacement Unit(string kind, TribeId tribe, CellCoord cell, StageRandom random)
        {
            // At the cell's centre: one person per cell of the formation (StartFormation).
            return new LevelPlacement(EntityKind.Unit, kind, tribe, CellCentre(cell),
                Angle.FromSteps(random.NextInt(Angle.StepsPerTurn)), 0, null, ScriptRef.None);
        }

        private static CellCoord Shift(int x, int z, int ox, int oz, int side) => Wrap(x + ox, z + oz, side);

        private static CellCoord Wrap(int x, int z, int side) => new CellCoord(TorusMath.Wrap(x, side), TorusMath.Wrap(z, side));

        private static WorldCoord CellCentre(CellCoord cell) =>
            WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));

        // Where an object of the generator stands: scenery at the centre of the cell it took (MapGenContext.Occupied), as every
        // tree, plant and head of the original; people free inside theirs.
        private static WorldCoord PositionOf(in MapObject item, int ox, int oz, int side) => item.Kind == EntityKind.Scenery
            ? CellCentre(Shift(item.Position.CellX, item.Position.CellZ, ox, oz, side))
            : ToWorld(item.Position, ox, oz, side);

        // Q16 cells → world units (512 per cell), shifted by the view origin and wrapped.
        private static WorldCoord ToWorld(GenPoint p, int ox, int oz, int side)
        {
            int span = side * MapMetrics.UnitsPerCell;
            int x = (int)((((long)p.X * MapMetrics.UnitsPerCell) >> 16) + ((long)ox * MapMetrics.UnitsPerCell)) % span;
            int z = (int)((((long)p.Z * MapMetrics.UnitsPerCell) >> 16) + ((long)oz * MapMetrics.UnitsPerCell)) % span;
            return WorldCoord.FromUnits(x, z);
        }
    }
}
