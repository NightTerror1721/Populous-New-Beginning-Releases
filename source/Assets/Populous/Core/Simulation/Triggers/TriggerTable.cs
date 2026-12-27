using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// The level's triggers compiled against the match's pieces, their states and their condition progress (plan F10.6). Built
    /// once by the match factory; the <see cref="TriggerSystem"/> runs them.
    /// </summary>
    public sealed class TriggerTable : IStateHashable, ITriggerTableView
    {
        private readonly CompiledTrigger[] _triggers;
        private readonly TriggerState[] _states;
        private readonly int[] _conditionState;

        private TriggerTable(CompiledTrigger[] triggers, int stateWords)
        {
            _triggers = triggers;
            _states = new TriggerState[triggers.Length];
            _conditionState = new int[stateWords];
            for (int i = 0; i < triggers.Length; i++)
            {
                LevelTrigger t = triggers[i].Source;
                _states[i] = new TriggerState { Active = t.Gates.StartActive, UsesLeft = t.Gates.Uses, Delay = -1 };
            }
        }

        /// <summary>No triggers.</summary>
        public static TriggerTable Empty { get; } = new TriggerTable(Array.Empty<CompiledTrigger>(), 0);

        /// <summary>Triggers.</summary>
        public int Count => _triggers.Length;

        /// <summary>Trigger <paramref name="index"/>.</summary>
        public CompiledTrigger this[int index] => _triggers[index];

        /// <summary>The state of trigger <paramref name="index"/>.</summary>
        public ref TriggerState State(int index) => ref _states[index];

        /// <summary>A condition's progress and state words.</summary>
        public Span<int> ConditionBlock(int trigger, int condition) =>
            new Span<int>(_conditionState, _triggers[trigger].ConditionState[condition],
                CompiledEffect.ProgressWords + _triggers[trigger].Conditions[condition].StateWords);

        /// <summary>Compiles the triggers of <paramref name="level"/> for <paramref name="world"/>.</summary>
        /// <exception cref="PieceCompileException">A trigger does not compile; the paths name it.</exception>
        public static TriggerTable Build(LevelDefinition level, World world)
        {
            PieceContent content = world.Definitions.Content;
            var compiler = new PieceCompiler(content.Registry, world.Definitions.Source, content.Tables);
            var triggers = new CompiledTrigger[level.Triggers.Count];
            int words = 0;
            for (int i = 0; i < triggers.Length; i++)
            {
                LevelTrigger trigger = level.Triggers[i];
                string path = "triggers[" + i + "]";
                var conditions = new CompiledPiece[trigger.Conditions.Count];
                var offsets = new int[conditions.Length];
                for (int c = 0; c < conditions.Length; c++)
                {
                    conditions[c] = compiler.Compile(trigger.Conditions[c], path + ".conditions[" + c + "]", PieceFamily.Condition);
                    offsets[c] = words;
                    words += CompiledEffect.ProgressWords + conditions[c].StateWords;
                }

                int actions = trigger.Actions.Count == 0 ? -1 : compiler.CompileActions(trigger.Actions, path + ".actions");
                triggers[i] = new CompiledTrigger(trigger, PlaceOf(world, level, trigger), conditions, offsets, actions, FindSite(world, level, trigger));
            }

            compiler.ThrowIfErrors();
            return new TriggerTable(triggers, words);
        }

        /// <summary><see cref="TriggerState.Delay"/> of a trigger met at a vault, waiting for its worshipper to fire it.</summary>
        public const int HeldBySite = -2;

        /// <summary>True when trigger <paramref name="index"/> is met at its vault and waits to be fired.</summary>
        public bool IsHeld(int index) => (uint)index < (uint)_states.Length && _states[index].Delay == HeldBySite && !_states[index].Spent;

        /// <summary>Fires a held trigger at its next check (the vault's shaman inside).</summary>
        public void Release(int index)
        {
            if (IsHeld(index))
            {
                _states[index].Delay = 0;
            }
        }

        /// <summary>Activates a trigger (a link or script): it fires at its next check.</summary>
        public void Activate(int index)
        {
            if ((uint)index < (uint)_states.Length && !_states[index].Spent)
            {
                _states[index].Active = true;
                _states[index].Forced = true;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_states.Length);
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].AppendTo(ref hasher);
            }

            hasher.Add(new ReadOnlySpan<int>(_conditionState));
        }

        private static bool IsLinked(LevelDefinition level, int placement)
        {
            foreach (LevelTrigger other in level.Triggers)
            {
                foreach (LevelElementRef link in other.Links)
                {
                    if (link.Kind == LevelElementKind.Placement && link.Index == placement)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Where a trigger stands: with its site, which is put on the centre of its cell, when the level has both on one spot (the
        // vault's stands beside it).
        private static WorldCoord PlaceOf(World world, LevelDefinition level, LevelTrigger trigger)
        {
            if (trigger.Site < 0)
            {
                return trigger.Position;
            }

            LevelPlacement site = level.Placements[trigger.Site];
            return site.Kind == EntityKind.Scenery && site.Position == trigger.Position
                && world.Definitions.TryFindScenery(site.DefinitionId, out DefinitionIndex definition)
                ? world.Entities.SceneryPlace(definition, site.Position)
                : trigger.Position;
        }

        // The worship site of a trigger (plan F12.5, D1): the one on its site placement's cell; without one named, the one on its
        // cell, else the nearest within its area (the vault's trigger stands by it).
        private static EntityId FindSite(World world, LevelDefinition level, LevelTrigger trigger)
        {
            MapMetrics metrics = world.Map.Metrics;
            if (trigger.Site >= 0)
            {
                // A site some trigger links is made when that trigger fires (D7): none yet.
                return IsLinked(level, trigger.Site) ? EntityId.None
                    : WorshipSites.SiteAt(world, metrics.CellOf(level.Placements[trigger.Site].Position));
            }

            CellCoord centre = metrics.CellOf(trigger.Position);
            int radius = Math.Max(1, trigger.CellRadius);
            for (int ring = 0; ring <= radius; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring)
                        {
                            continue;
                        }

                        EntityId site = WorshipSites.SiteAt(world, metrics.WrapCell(centre.X + dx, centre.Z + dz));
                        if (!site.IsNone)
                        {
                            return site;
                        }
                    }
                }
            }

            return EntityId.None;
        }

        /// <inheritdoc />
        ref readonly TriggerState ITriggerTableView.State(int index) => ref State(index);

        /// <inheritdoc />
        ReadOnlySpan<int> ITriggerTableView.ConditionBlock(int trigger, int condition) => ConditionBlock(trigger, condition);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, compiled from the level: _triggers
            writer.Add(_states.Length);
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].WriteState(writer);
            }

            writer.AddArray(_conditionState);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_states.Length);
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].ReadState(reader);
            }

            reader.ReadArray(_conditionState.AsSpan());
        }
    }
}
