using System;
using Populous.AI.MapAnalysis;
using Populous.Core.Diagnostics;
using Populous.Core.Serialization;
using Populous.Simulation;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What every AI of a match shares (plan F15.3): the content index, the world census and, on a fog level, the sight
    /// source. Built once by <see cref="AiSystem"/>.
    /// </summary>
    public sealed class AiShared
    {
        private readonly Populous.Core.Spatial.MapMetrics _metrics;

        /// <summary>Shared knowledge for <paramref name="view"/>; <paramref name="fog"/> from the level's rules.</summary>
        public AiShared(IWorldView view, bool fog, ILog log = null, IVisibilitySource visibility = null, int analysisCellsPerTick = 2048,
            int resourceTicks = 480, int chokeWidth = 4, int neckWidth = 3)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            Log = log ?? NullLog.Instance;
            Clock = new AiClock(view.Rate);
            Content = new AiContentIndex(view.Definitions, view.Spells, Log);
            Census = new AiWorldCensus(Content);
            Analyzer = new MapAnalyzer(view.Map.Metrics, Clock.PerTick(analysisCellsPerTick), Clock.Ticks(resourceTicks), chokeWidth, neckWidth, LandBridgeSpell(Content), RaiseSpell(Content));
            Fog = fog;
            _metrics = view.Map.Metrics;
            if (fog)
            {
                if (visibility != null)
                {
                    Visibility = visibility;
                }
                else if (view.Visibility.Enabled)
                {
                    Visibility = new LayerVisibility(view.Visibility); // the match's fog of war (plan F13.12)
                }
                else
                {
                    // Fog asked for (tests, setups) on a match without one: the AI's own sight model.
                    Provisional = new ProvisionalVisibility(view.Map.Metrics);
                    Visibility = Provisional;
                }
            }
        }

        /// <summary>Converts AI durations (authored at 48 ticks per second) to the match rate.</summary>
        public AiClock Clock { get; }

        /// <summary>The match's content as the AI reads it.</summary>
        public AiContentIndex Content { get; }

        /// <summary>People, buildings and vehicles per tribe.</summary>
        public AiWorldCensus Census { get; }

        /// <summary>The shared map analysis job (plan F15.4); <see cref="Map"/> is its latest snapshot.</summary>
        public MapAnalyzer Analyzer { get; }

        /// <summary>What the map analysis knows (latest snapshot).</summary>
        public MapFacts Map => Analyzer.Current;

        /// <summary>Whether the level has fog of war (only then sight and memory matter).</summary>
        public bool Fog { get; }

        /// <summary>Sight under fog (the match's layer, <see cref="LayerVisibility"/>); null without fog.</summary>
        public IVisibilitySource Visibility { get; }

        /// <summary>The AI's own sight model when fog is asked for on a match without one (Perception recomputes it); else null.</summary>
        public ProvisionalVisibility Provisional { get; }

        /// <summary>Where the AI logs.</summary>
        public ILog Log { get; }

        /// <summary>Targets and waves the AIs share with their allies (plan F15.11a-4b).</summary>
        public Strategy.AllyBoard Allies { get; } = new Strategy.AllyBoard();

        /// <summary>Writes the shared state that changes during a match (plan F17.3 S.4). Content, fog and the log are fixed at build.</summary>
        internal void WriteState(StateWriter writer)
        {
            Census.WriteState(writer);
            Analyzer.WriteState(writer);
            writer.Add(Provisional != null);
            Provisional?.WriteState(writer);
            Allies.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Census.ReadState(reader);
            Analyzer.ReadState(reader);
            bool saved = reader.ReadBool();
            if (saved && Provisional == null)
            {
                // A save from before the fog of war (F13.12) on a fog level: its sight model is now the match's layer.
                new ProvisionalVisibility(_metrics).ReadState(reader);
            }
            else if (saved != (Provisional != null))
            {
                throw new StateFormatException("the saved AI sight model does not match the level's fog rule");
            }
            else
            {
                Provisional?.ReadState(reader);
            }
            Allies.ReadState(reader);
        }

        // The spell that raises land between two places (ai spell role Route with the Terrain role): −1 when none.
        private static int LandBridgeSpell(AiContentIndex content)
        {
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                Populous.Data.Definitions.AiTraits traits = content.Spell(spell);
                if (traits.SpellRole == Populous.Data.Definitions.AiSpellRole.Route && (traits.Roles & Populous.Data.Definitions.AiRoles.Terrain) != 0)
                {
                    return spell;
                }
            }

            return -1;
        }

        // The first spell that raises land out of the sea (terrain use raise: the volcano), −1 if none.
        private static int RaiseSpell(AiContentIndex content)
        {
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                if ((content.Spell(spell).TerrainUses & Populous.Data.Definitions.AiTerrainUses.Raise) != 0)
                {
                    return spell;
                }
            }

            return -1;
        }
    }
}
