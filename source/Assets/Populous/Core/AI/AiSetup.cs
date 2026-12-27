using System;
using System.Collections.Generic;
using Populous.AI.Influence;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Data.AI;

namespace Populous.AI
{
    /// <summary>
    /// What every tribe's AI is made of: the parameter catalog, the task handlers and the module factories in think order
    /// (knowledge, strategy, managers). Built once by the composition root and shared by all tribes and matches.
    /// </summary>
    public sealed class AiSetup
    {
        private readonly List<IAiModuleFactory> _modules = new List<IAiModuleFactory>();

        private readonly int[] _skillIndices;
        private readonly int[] _expertIndices;

        /// <summary>
        /// Creates a setup with no modules and no handlers; <paramref name="openings"/> null = no opening templates,
        /// <paramref name="skills"/> null = no difficulty curves (the skill level changes nothing).
        /// </summary>
        /// <exception cref="KeyNotFoundException">A skill curve, an expert setting or a character setting names a parameter the catalog does not have.</exception>
        public AiSetup(AiParameterCatalog catalog, AiOpeningCatalog openings = null, AiSkillCatalog skills = null,
            AiCharacterCatalog characters = null)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Openings = openings ?? AiOpeningCatalog.Empty;
            Skills = skills ?? AiSkillCatalog.Empty;
            _skillIndices = new int[Skills.CurveCount];
            for (int i = 0; i < _skillIndices.Length; i++)
            {
                _skillIndices[i] = Catalog.Require(Skills.CurveAt(i).Id);
            }

            _expertIndices = new int[Skills.ExpertCount];
            for (int i = 0; i < _expertIndices.Length; i++)
            {
                _expertIndices[i] = Catalog.Require(Skills.ExpertAt(i).Id);
            }

            Characters = characters ?? AiCharacterCatalog.Empty;
            for (int i = 0; i < Characters.Count; i++)
            {
                for (int s = 0; s < Characters[i].SettingCount; s++)
                {
                    Catalog.Require(Characters[i].SettingAt(s).Id);
                }
            }

            Handlers = new AiTaskHandlers();
        }

        /// <summary>The AI characters (plan F15.11a-2).</summary>
        public AiCharacterCatalog Characters { get; }

        /// <summary>True: every AI tribe starts with a skirmish character drawn at random (<see cref="DrawCharacters"/>).</summary>
        public bool DrawsCharacters { get; private set; }

        /// <summary>
        /// Every AI tribe starts with a character drawn among the skirmish ones (use both) with its own random stream; a
        /// level or script may set another one later. Without it a tribe has no character until one is set.
        /// </summary>
        public AiSetup DrawCharacters()
        {
            DrawsCharacters = true;
            return this;
        }

        /// <summary>The difficulty curves and presets (plan F15.11a).</summary>
        public AiSkillCatalog Skills { get; }

        /// <summary>The parameter index skill curve <paramref name="curve"/> sets.</summary>
        public int SkillParameter(int curve) => _skillIndices[curve];

        /// <summary>The parameter index expert setting <paramref name="setting"/> sets.</summary>
        public int ExpertParameter(int setting) => _expertIndices[setting];

        /// <summary>The opening templates (plan F15.6b).</summary>
        public AiOpeningCatalog Openings { get; }

        /// <summary>Every AI parameter.</summary>
        public AiParameterCatalog Catalog { get; }

        /// <summary>One handler per task kind.</summary>
        public AiTaskHandlers Handlers { get; }

        /// <summary>Module factories in think order.</summary>
        public IReadOnlyList<IAiModuleFactory> Modules => _modules;

        /// <summary>
        /// Appends the modules every AI needs, in think order, and registers their task handlers: knowledge (Perception,
        /// Capabilities, Valuation, Threats: plan F15.3; Influence, MapAnalysis: F15.4; the shared map analysis runs in
        /// AiSystem, the module keeps the tribe's part), then the operation managers (Base, Wood, Economy, Scouting: F15.5; Construction, Training: F15.6; Defence (F15.7) right after Base so its Emergency answers take soldiers first; Shaman and Spells (F15.9a) next, so a retreat or a cast takes the shaman before a conversion or worship trip; Terrain (F15.9b) after Military; Openings last, so its settings apply from the next turn; Wood claims its gatherers before Economy houses idle braves). Later phases add
        /// the rest of the standard modules here. With <paramref name="strategist"/> the strategist (F15.11a-3) and the tactic runner (F15.11b) think right after
        /// knowledge, before every manager; without it managers keep their own rules (tests). Call it once per setup.
        /// </summary>
        /// <param name="strategist">Adds the strategist.</param>
        public AiSetup AddStandardModules(bool strategist = false)
        {
            Handlers.Register(new HouseTaskHandler()).Register(new ReturnTaskHandler(AiTaskKind.BringBack))
                .Register(new ReturnTaskHandler(AiTaskKind.FetchLost)).Register(new WorshipTaskHandler()).Register(new CastTaskHandler(AiTaskKind.ConvertWild))
                .Register(new CastTaskHandler(AiTaskKind.CastSpell))
                .Register(new WoodTripTaskHandler(AiTaskKind.StockWood)).Register(new WoodTripTaskHandler(AiTaskKind.CollectPiles))
                .Register(new UnhouseTaskHandler()).Register(new ScoutTaskHandler()).Register(new ScoutTaskHandler(AiTaskKind.Ferry)).Register(new WatchTaskHandler())
                .Register(new BuildTaskHandler()).Register(new RepairTaskHandler()).Register(new TrainTaskHandler())
                .Register(new DefendTaskHandler()).Register(new GuardTaskHandler(AiTaskKind.Guard))
                .Register(new GuardTaskHandler(AiTaskKind.Patrol)).Register(new PopulateTowerTaskHandler())
                .Register(new AttackTaskHandler()).Register(new SabotageTaskHandler())
                .Register(new PreachTaskHandler()).Register(new SendAllToTaskHandler())
                .Register(new ReturnTaskHandler(AiTaskKind.Retreat))
                .Register(new ReturnTaskHandler(AiTaskKind.FollowArmy)).Register(new CastTaskHandler(AiTaskKind.Bridge))
                .Register(new CastTaskHandler(AiTaskKind.Cut)).Register(new CastTaskHandler(AiTaskKind.Swamp)).Register(new CastTaskHandler(AiTaskKind.Flatten))
                .Register(new VehicleTaskHandler(AiTaskKind.BuildVehicle)).Register(new VehicleTaskHandler(AiTaskKind.FetchVehicle));
            AddModule(PerceptionModule.Factory).AddModule(CapabilitiesModule.Factory).AddModule(ValuationModule.Factory)
                .AddModule(ThreatsModule.Factory).AddModule(InfluenceModule.Factory).AddModule(MapAnalysisModule.Factory);
            if (strategist)
            {
                AddModule(Strategy.StrategistModule.Factory).AddModule(Tactics.TacticsModule.Factory);
            }

            return AddModule(BaseModule.Factory).AddModule(DefenceModule.Factory).AddModule(ShamanModule.Factory).AddModule(SpellsModule.Factory)
                .AddModule(WoodModule.Factory).AddModule(EconomyModule.Factory)
                .AddModule(ConstructionModule.Factory).AddModule(TrainingModule.Factory).AddModule(MilitaryModule.Factory).AddModule(TerrainModule.Factory)
                .AddModule(TransportModule.Factory)
                .AddModule(ScoutingModule.Factory).AddModule(Strategy.OpeningsModule.Factory);
        }

        /// <summary>
        /// Checks that the catalog has every parameter the AI reads (throws <see cref="KeyNotFoundException"/> naming the
        /// first missing one), so an app can refuse stale baked parameters before a match starts.
        /// </summary>
        public AiSetup Validate()
        {
            _ = new Parameters.AiParameters(Catalog);
            _ = new Parameters.AiFrameParameters(Catalog);
            _ = new Parameters.AiKnowledgeParameters(Catalog);
            _ = new Parameters.AiMapParameters(Catalog);
            _ = new Parameters.AiOperationsParameters(Catalog);
            _ = new Parameters.AiMilitaryParameters(Catalog);
            _ = new Parameters.AiSpellParameters(Catalog);
            _ = new Parameters.AiStrategyParameters(Catalog);
            _ = new Parameters.AiTacticParameters(Catalog);
            for (int i = 0; i < Openings.Count; i++)
            {
                AiOpening opening = Openings[i];
                for (int s = 0; s < opening.Steps.Count; s++)
                {
                    for (int k = 0; k < opening.Steps[s].Settings.Count; k++)
                    {
                        Catalog.Require(opening.Steps[s].Settings[k].Id);
                    }
                }
            }

            return this;
        }

        /// <summary>Appends a module (it thinks after the ones already added).</summary>
        public AiSetup AddModule(IAiModuleFactory factory)
        {
            _modules.Add(factory ?? throw new ArgumentNullException(nameof(factory)));
            return this;
        }
    }
}
