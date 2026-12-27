using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// What pieces work with (plan F10, §3.1): the world, the compiled content, the selector and its buffer, the spawner, the
    /// status, harm and ownership services, the effect arena, and helpers to run action lists, emit cues and end effects.
    /// Owned by <see cref="World"/>.
    /// </summary>
    public sealed class EffectServices : IEffectReleaseListener
    {
        private const int MaxDepth = 8;

        private readonly int[] _scratch;
        private readonly SelectionBuffer[] _selections = new SelectionBuffer[MaxDepth];
        private readonly List<EntityId>[] _lists = new List<EntityId>[MaxDepth];
        private readonly List<EntityId>[] _secondLists = new List<EntityId>[MaxDepth];
        private int _scratchTop;
        private int _depth;

        internal EffectServices(World world, ulong seed)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
            Seed = seed;
            Content = world.Definitions.Content;
            Arena = new EffectStateArena();
            Selector = new Selector(world.Entities, new TerrainSampler(world.Map), Content.Tables.Pool, world.Carries, world.Footprints, world.Rosters,
                world.Relations);
            for (int i = 0; i < MaxDepth; i++)
            {
                _selections[i] = new SelectionBuffer(Math.Max(256, Content.Tables.Selectors.MaxCellsPerSide() * 4));

                // As much room as a selection: a piece listing what it picked (a crowd under a whirlwind) never grows it mid-match.
                _lists[i] = new List<EntityId>(_selections[i].Capacity);
                _secondLists[i] = new List<EntityId>(_selections[i].Capacity);
            }
            Spawner = new EffectSpawner(this);
            _scratch = new int[Content.ScratchStateWords * 8];
        }

        /// <summary>The world.</summary>
        public World World { get; }

        /// <summary>The match seed effects derive their streams from.</summary>
        public ulong Seed { get; }

        /// <summary>Compiled content.</summary>
        public PieceContent Content { get; }

        /// <summary>State blocks and private arguments of live effects.</summary>
        public EffectStateArena Arena { get; }

        /// <summary>The selector.</summary>
        public Selector Selector { get; }

        /// <summary>
        /// The selection buffer of the current action depth: a piece reads it before it selects again, and actions run from
        /// inside a piece (lists, status end actions) select into the next buffer, so they never overwrite what it iterates.
        /// </summary>
        public SelectionBuffer Selection => _selections[_depth];

        /// <summary>
        /// A scratch list of the current action depth, like <see cref="Selection"/>: a piece copies what it will change into it
        /// (the selection may move under it) and empties it before it returns; actions it runs use the next depth's list.
        /// </summary>
        public List<EntityId> Scratch => _lists[_depth];

        /// <summary>A second scratch list of the current depth, for a piece that keeps two (the buildings it picked and one's occupants).</summary>
        public List<EntityId> SecondScratch => _secondLists[_depth];

        /// <summary>Creates effects.</summary>
        public EffectSpawner Spawner { get; }

        /// <summary>Runs the scripts of script pieces (plan F10.20; the null host until F15 plugs Lua in).</summary>
        public IScriptPieceHost ScriptHost { get; set; } = NullScriptPieceHost.Instance;

        /// <summary>Statuses.</summary>
        public StatusService Statuses => World.Statuses;

        /// <summary>Damage and death.</summary>
        public UnitHarm Harm => World.Harm;

        /// <summary>Ownership.</summary>
        public UnitOwnership Ownership => World.Ownership;

        /// <summary>True while the effect system runs its pass (effects spawned then wait for the next turn).</summary>
        public bool InEffectPass { get; internal set; }

        /// <summary>Actions skipped because lists nested past the scratch room (tests and stats).</summary>
        public int SkippedActions { get; private set; }

        /// <summary>The current turn.</summary>
        public long Turn => World.Tick / World.ActivityTicksPerTurn;

        /// <summary>Selects with selector <paramref name="selector"/> around <paramref name="context"/>'s points into <see cref="Selection"/>.</summary>
        public int Select(int selector, ref PieceContext context, int sizeOverride = -1)
        {
            if (selector < 0)
            {
                Selection.Clear();
                return 0;
            }

            SelectorSpec spec = Content.Tables.Selectors[selector];
            WorldCoord centre;
            switch (spec.Centre)
            {
                case SelectorCentre.Self:
                    centre = context.Position;
                    break;
                case SelectorCentre.Origin:
                    centre = context.Origin;
                    break;
                case SelectorCentre.TargetEntity:
                    centre = PositionOf(context.TargetEntity, context.Target);
                    break;
                case SelectorCentre.TargetCell:
                    centre = World.Map.Metrics.CellCenter(World.Map.Metrics.CellOf(context.Target));
                    break;
                default:
                    centre = context.Target;
                    break;
            }

            var frame = new SelectorFrame(centre, context.Origin, context.Tribe, context.Source, sizeOverride);
            return Selector.Select(in spec, in frame, Selection, ref context.Rng);
        }

        /// <summary>Whether the unit <paramref name="unit"/> passes selector <paramref name="selector"/>'s filters for <paramref name="context"/>'s tribe (not its place).</summary>
        public bool Fits(int selector, ref PieceContext context, EntityId unit)
        {
            if (selector < 0 || unit == context.Source)
            {
                return false;
            }

            SelectorSpec spec = Content.Tables.Selectors[selector];
            return Selector.Fits(in spec, context.Tribe, unit);
        }

        /// <summary>Where an entity stands, or <paramref name="fallback"/> when it is gone.</summary>
        public WorldCoord PositionOf(EntityId id, WorldCoord fallback)
        {
            EntityRegistry e = World.Entities;
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    return e.Units.IsAlive(id) ? e.Units.Get(id).Transform.Position : fallback;
                case EntityKind.Building:
                    return e.Buildings.IsAlive(id) ? e.Buildings.Get(id).Transform.Position : fallback;
                case EntityKind.Scenery:
                    return e.Scenery.IsAlive(id) ? e.Scenery.Get(id).Transform.Position : fallback;
                case EntityKind.Vehicle:
                    return e.Vehicles.IsAlive(id) ? e.Vehicles.Get(id).Transform.Position : fallback;
                case EntityKind.Effect:
                    return e.Effects.IsAlive(id) ? e.Effects.Get(id).Transform.Position : fallback;
                default:
                    return fallback;
            }
        }

        /// <summary>The altitude of entity <paramref name="id"/>, or <paramref name="fallback"/> when it is gone.</summary>
        public int AltitudeOf(EntityId id, int fallback)
        {
            EntityRegistry e = World.Entities;
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    return e.Units.IsAlive(id) ? e.Units.Get(id).Transform.Altitude : fallback;
                case EntityKind.Building:
                    return e.Buildings.IsAlive(id) ? e.Buildings.Get(id).Transform.Altitude : fallback;
                case EntityKind.Scenery:
                    return e.Scenery.IsAlive(id) ? e.Scenery.Get(id).Transform.Altitude : fallback;
                case EntityKind.Vehicle:
                    return e.Vehicles.IsAlive(id) ? e.Vehicles.Get(id).Transform.Altitude : fallback;
                case EntityKind.Effect:
                    return e.Effects.IsAlive(id) ? e.Effects.Get(id).Transform.Altitude : fallback;
                default:
                    return fallback;
            }
        }

        /// <inheritdoc />
        public void OnEffectReleasing(EntityId id, ref EffectData effect)
        {
            World.Swarms.Remove(id);
            Arena.Free(effect.StateOffset, effect.StateWords);
            Arena.Free(effect.ArgsOffset, effect.ArgsWords);
            effect.StateOffset = -1;
            effect.ArgsOffset = -1;
        }

        /// <summary>Emits a cue at <paramref name="at"/> for <paramref name="effect"/>.</summary>
        public void Cue(EntityId effect, int cue, WorldCoord at, int height = 0, int param = 0)
        {
            if (cue >= 0)
            {
                World.Events?.Emit(EffectEvents.CueEvent(World.Tick, effect, cue, height, param, at));
            }
        }

        /// <summary>Ends a live effect: released at the end of the tick, <c>effect.ended</c> now. False when it was already ending.</summary>
        public bool End(EntityId effect)
        {
            EntityPool<EffectData> pool = World.Entities.Effects;
            if (!pool.IsAlive(effect))
            {
                return false;
            }

            ref EffectData data = ref pool.Get(effect);
            if ((data.Flags & EffectFlags.Ending) != 0)
            {
                return false;
            }

            data.Flags |= EffectFlags.Ending;
            World.Entities.RequestDestroy(effect);
            World.Events?.Emit(EffectEvents.EndedEvent(World.Tick, effect, data.Definition));
            return true;
        }

        /// <summary>
        /// Runs action list <paramref name="list"/> with the points and tribe of <paramref name="from"/> (fresh state for each
        /// use; lists may nest). Returns the hits.
        /// </summary>
        public int RunActions(int list, ref PieceContext from)
        {
            if (_depth + 1 >= MaxDepth)
            {
                SkippedActions++;
                return 0;
            }

            _depth++;
            try
            {
                return RunActionsAtDepth(list, ref from);
            }
            finally
            {
                _depth--;
            }
        }

        private int RunActionsAtDepth(int list, ref PieceContext from)
        {
            int hits = 0;
            ReadOnlySpan<CompiledPiece> uses = Content.Tables.ActionLists.Uses(list);
            for (int i = 0; i < uses.Length; i++)
            {
                CompiledPiece use = uses[i];
                int words = use.StateWords;
                if (_scratchTop + words > _scratch.Length)
                {
                    SkippedActions++;
                    continue;
                }

                int top = _scratchTop;
                _scratchTop += words;
                Array.Clear(_scratch, top, words);
                PieceContext context = from;
                context.Args = Content.Tables.Pool.Slice(use.Args, use.ArgCount);
                context.State = new Span<int>(_scratch, top, words);
                context.Hits = 0;
                StepOutcome outcome = ((IActionPiece)Content.Registry[use.Piece]).Run(ref context);
                from.Rng = context.Rng;
                _scratchTop = top;
                if (outcome == StepOutcome.Hit)
                {
                    hits++;
                }
            }

            return hits;
        }

        /// <summary>Runs an action list on a unit (status end actions): target = the unit, tribe = <paramref name="tribe"/>.</summary>
        public int RunActionsOnUnit(int list, EntityId unit, WorldCoord at, TribeId tribe)
        {
            var context = new PieceContext
            {
                Services = this,
                Effect = EntityId.None,
                Tribe = tribe,
                Owner = tribe,
                Beneficiary = tribe,
                Position = at,
                Target = at,
                Origin = at,
                TargetEntity = unit,
                Rng = EffectRandom.Seed(Seed, unit.Raw ^ (ulong)World.Tick),
            };
            return RunActions(list, ref context);
        }

        /// <summary>
        /// Writes the effects' state (plan F17.3): the arena of piece state and the skipped-actions counter. The selection
        /// buffers, lists and scratch are per pass, empty between ticks.
        /// </summary>
        internal void WriteState(Populous.Core.Serialization.StateWriter writer)
        {
            Arena.WriteState(writer);
            writer.Add(SkippedActions);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(Populous.Core.Serialization.StateReader reader)
        {
            Arena.ReadState(reader);
            SkippedActions = reader.ReadInt();
        }
    }
}
