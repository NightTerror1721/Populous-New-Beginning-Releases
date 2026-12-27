using System;
using Populous.AI.Claims;
using Populous.AI.Emit;
using Populous.AI.Influence;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Saving;
using Populous.AI.Squads;
using Populous.AI.Strategy;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Randomness;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.AI;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Events;

namespace Populous.AI
{
    /// <summary>
    /// The AI of one tribe (AI design, module "frame"): its modules, tasks, unit claims, parameters, random stream and
    /// trace. <see cref="AiSystem"/> lets it see every event of every tick and gives it a turn every <c>aiTurnTicks</c>.
    /// A turn runs the due modules in order, then advances every task through its handler.
    /// </summary>
    public sealed class TribeAi : IAiControl, IStateHashable
    {
        private const ulong RandomStreamBase = 0xA1_0000;

        private readonly Roster.OwnUnits _units = new Roster.OwnUnits();
        private readonly IWorldView _view;
        private readonly AiTaskHandlers _handlers;
        private readonly AiSetup _setup;
        private readonly IAiModule[] _modules;
        private readonly LastAttack _lastAttack;
        private readonly bool[] _moduleEnabled;
        private bool _enabled = true;

        /// <summary>Creates the AI of <paramref name="tribe"/> with the modules of <paramref name="setup"/>.</summary>
        public TribeAi(TribeId tribe, AiSetup setup, IWorldView view, ISequencedCommandSink commands, ulong seed, AiShared shared)
        {
            if (tribe.IsNeutral)
            {
                throw new ArgumentException("the neutral owner has no AI", nameof(tribe));
            }

            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            Tribe = tribe;
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _handlers = setup.Handlers;
            Openings = setup.Openings;
            Parameters = new AiParameters(setup.Catalog, (shared ?? throw new ArgumentNullException(nameof(shared))).Clock);
            Frame = new AiFrameParameters(setup.Catalog);
            Tasks = new AiTaskStore();
            Claims = new UnitClaims();
            Orders = new AiOrders(commands, tribe);
            Rng = new SimRandom(seed, RandomStreamBase + tribe.Raw);
            Trace = new AiTrace();
            Shared = shared ?? throw new ArgumentNullException(nameof(shared));
            KnowledgeParameters = new AiKnowledgeParameters(setup.Catalog);
            Knowledge = new TribeKnowledge(tribe, shared);
            Capabilities = new CapabilitySet(tribe, shared);
            Valuation = new Valuation(tribe, shared);
            Threats = new ThreatList();
            Territory = new TribeTerritory();
            MapParameters = new AiMapParameters(setup.Catalog);
            Influence = new InfluenceMap(shared.Map.Side);
            MapFacts = new TribeMapFacts(view.Definitions.BuildingCount);
            OperationsParameters = new AiOperationsParameters(setup.Catalog);
            Base = new BaseLayout();
            Wood = new WoodBudget();
            Defence = new DefencePlan();
            MilitaryParameters = new AiMilitaryParameters(setup.Catalog);
            Squads = new SquadStore();
            SpellParameters = new AiSpellParameters(setup.Catalog);
            TerrainParameters = new AiTerrainParameters(setup.Catalog);
            TransportParameters = new AiTransportParameters(setup.Catalog);
            StrategyParameters = new AiStrategyParameters(setup.Catalog);
            TacticParameters = new AiTacticParameters(setup.Catalog);
            StrategyState = new Strategy.StrategyState();
            _setup = setup;
            SetSkill(AiSkillCatalog.DefaultSkill);
            if (setup.DrawsCharacters && setup.Characters.DrawableCount > 0)
            {
                SetCharacter(setup.Characters.DrawableAt(Rng.NextInt(setup.Characters.DrawableCount)));
            }

            _lastAttack = new LastAttack(this);
            _modules = new IAiModule[setup.Modules.Count];
            _moduleEnabled = new bool[_modules.Length];
            for (int i = 0; i < _modules.Length; i++)
            {
                _modules[i] = setup.Modules[i].Create(this) ?? throw new InvalidOperationException("a module factory returned null");
                _moduleEnabled[i] = true;
            }

            Ports.Resolve(_modules);

            // With a strategist, managers wait for its directives (no wave before its first think).
            StrategyState.Active = Module(AiModuleId.Strategist) != null;
        }

        /// <summary>The tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>AI turns had so far.</summary>
        public long Turn { get; private set; }

        /// <summary>True once the tribe was defeated: it never thinks again.</summary>
        public bool Defeated { get; private set; }

        /// <summary>Parameter values by layer.</summary>
        public AiParameters Parameters { get; }

        /// <summary>The character (plan F15.11a-2), or null: the parameters keep their defaults on the Character layer.</summary>
        public AiCharacter Character { get; private set; }

        /// <summary>
        /// Gives the tribe <paramref name="character"/> (null = none): the Character layer of the parameters is rebuilt, first the
        /// route mode weights from its traits (<see cref="Characters.CharacterTraits.ModeWeight"/>), then its own settings. The
        /// Skill layer is rebuilt on top (<see cref="SetSkill"/>); level and script values still win. Set it before the opening
        /// starts (an opening keeps the Character values it replaced and restores them when it hands over).
        /// </summary>
        public void SetCharacter(AiCharacter character)
        {
            Character = character;
            StrategyState.Awakening = character?.Awakening;
            Parameters.ClearLayer(AiParameterLayer.Character);
            if (character != null)
            {
                ApplyCharacter(character);
            }

            SetSkill(Skill); // the expert profile depends on the character (one that never attacks)
        }

        private void ApplyCharacter(AiCharacter character)
        {
            for (int mode = 0; mode <= (int)AttackMode.Pass; mode++)
            {
                Parameters.Set(MilitaryParameters.ModeWeight((AttackMode)mode), AiParameterLayer.Character,
                    Characters.CharacterTraits.ModeWeight(character, (AttackMode)mode));
            }

            Parameters.Set(MilitaryParameters.TransitAvoid, AiParameterLayer.Character, Characters.CharacterTraits.TransitAvoid(character));

            for (int i = 0; i < character.SettingCount; i++)
            {
                Parameters.Set(Parameters.Catalog.Require(character.SettingAt(i).Id), AiParameterLayer.Character, character.SettingAt(i).Value);
            }
        }

        /// <summary>Puts the tribe to sleep until <paramref name="awakening"/> wakes it (null = awake now, without waking effects).</summary>
        public void SetAwakening(AiAwakening awakening) => StrategyState.Awakening = awakening;

        /// <summary>
        /// Wakes a dormant tribe (plan F15.11a-4c): it becomes its awakening's character (if any), holds a grudge of at least
        /// <see cref="WakeGrudge"/> against <paramref name="by"/> and records it in the trace. False if it was awake.
        /// </summary>
        public bool Awaken(AiAwakenTrigger trigger, TribeId by = default)
        {
            AiAwakening awakening = StrategyState.Awakening;
            if (awakening == null)
            {
                return false;
            }

            StrategyState.Awakening = null;
            if (awakening.Becomes != null)
            {
                AiCharacter becomes = _setup.Characters.Find(awakening.Becomes);
                if (becomes != null)
                {
                    SetCharacter(becomes);
                    StrategyState.Awakening = null; // awake: the new character's own awakening is not re-applied
                }
            }

            if (!by.IsNeutral && by != Tribe)
            {
                StrategyState.SetGrudge(by, Math.Max(WakeGrudge, StrategyState.Grudge(by)));
            }

            Trace.Record(_view.Tick, AiModuleId.Strategist, AiTraceKind.Decision, (uint)trigger, AwakenedReason, by.Raw);
            return true;
        }

        /// <summary>The grudge a tribe that wakes a dormant AI starts with.</summary>
        public const int WakeGrudge = 50;

        /// <summary>Trace reason of an awakening (subject = trigger flag; A = the tribe that woke it).</summary>
        public const ushort AwakenedReason = 13;

        /// <summary>The skill level 0-255 (plan F15.11a; <see cref="AiSkillCatalog.DefaultSkill"/> unless set).</summary>
        public int Skill { get; private set; }

        /// <summary>
        /// Sets the skill level (clamped to 0-255): the skill layer of the parameters is rebuilt from the difficulty curves
        /// (Value curves replace the layers below, Scale curves multiply them), then from <see cref="AiSkillCatalog.ExpertSkill"/>
        /// up the expert profile replaces its parameters (character values too, except the 0 attacks of a character that never
        /// attacks). Level and script values still win.
        /// </summary>
        public void SetSkill(int skill)
        {
            Skill = Math.Max(0, Math.Min(255, skill));
            Parameters.ClearLayer(AiParameterLayer.Skill);
            AiSkillCatalog skills = _setup.Skills;
            for (int i = 0; i < skills.CurveCount; i++)
            {
                AiSkillCurve curve = skills.CurveAt(i);
                int value = curve.Evaluate(Skill);
                if (curve.Kind == AiSkillCurveKind.Scale)
                {
                    Parameters.SetScale(_setup.SkillParameter(i), value);
                }
                else
                {
                    Parameters.Set(_setup.SkillParameter(i), AiParameterLayer.Skill, value);
                }
            }

            if (Skill >= skills.ExpertSkill)
            {
                int maxAttacks = MilitaryParameters.MaxAttacks;
                bool neverAttacks = Parameters.IsSet(maxAttacks, AiParameterLayer.Character)
                    && Parameters.GetLayer(maxAttacks, AiParameterLayer.Character) == 0;
                for (int i = 0; i < skills.ExpertCount; i++)
                {
                    int index = _setup.ExpertParameter(i);
                    if (index != maxAttacks || !neverAttacks)
                    {
                        Parameters.Set(index, AiParameterLayer.Skill, skills.ExpertAt(i).Value); // over its curve
                    }
                }
            }
        }

        /// <summary>Indices of the frame's parameters.</summary>
        public AiFrameParameters Frame { get; }

        /// <summary>Its tasks.</summary>
        public AiTaskStore Tasks { get; }

        /// <summary>Who owns which of its units.</summary>
        public UnitClaims Claims { get; }

        /// <summary>Order emitter (source Computer).</summary>
        public AiOrders Orders { get; }

        /// <summary>Its random stream.</summary>
        public SimRandom Rng { get; }

        /// <summary>Its decision trace.</summary>
        public AiTrace Trace { get; }

        /// <summary>What every AI of the match shares (content index, census, sight).</summary>
        public AiShared Shared { get; }

        /// <summary>Indices of the knowledge modules' parameters.</summary>
        public AiKnowledgeParameters KnowledgeParameters { get; }

        /// <summary>What it knows of itself and its enemies (Perception keeps it).</summary>
        public TribeKnowledge Knowledge { get; }

        /// <summary>What it can do (Capabilities keeps it).</summary>
        public CapabilitySet Capabilities { get; }

        /// <summary>What everything is worth to this tribe (Valuation keeps it).</summary>
        public Valuation Valuation { get; }

        /// <summary>Current threats (Threats keeps it).</summary>
        public ThreatList Threats { get; }

        /// <summary>The tribe's territory round its buildings (Threats refreshes it each turn).</summary>
        public TribeTerritory Territory { get; }

        /// <summary>The layout version <see cref="ReadState"/> is reading (modules read their state with it); <see cref="SaveVersion"/> otherwise.</summary>
        internal ushort ReadingVersion { get; private set; } = SaveVersion;

        /// <summary>The opening templates of its setup (plan F15.6b).</summary>
        public AiOpeningCatalog Openings { get; }

        /// <summary>Indices of the map analysis and influence parameters.</summary>
        public AiMapParameters MapParameters { get; }

        /// <summary>Who is strong where, as this tribe knows it (Influence keeps it).</summary>
        public InfluenceMap Influence { get; }

        /// <summary>Approaches to the base and build spots (MapAnalysis keeps it).</summary>
        public TribeMapFacts MapFacts { get; }

        /// <summary>Indices of the operation managers' parameters.</summary>
        public AiOperationsParameters OperationsParameters { get; }

        /// <summary>The shape of the base (Base keeps it).</summary>
        public BaseLayout Base { get; }

        /// <summary>The wood account (Wood keeps it).</summary>
        public WoodBudget Wood { get; }

        /// <summary>The defence posts and tower sites (Defence keeps the AI's own, plan F15.7b).</summary>
        public DefencePlan Defence { get; }

        private readonly EntityId[] _postUnits = new EntityId[Populous.Simulation.Commands.Orders.OrderLimits.MaxListedUnits];

        /// <summary>Indices of the Military manager's and the squads' parameters (plan F15.8).</summary>
        public AiMilitaryParameters MilitaryParameters { get; }

        /// <summary>The squads of the tribe's attack tasks (plan F15.8a).</summary>
        public SquadStore Squads { get; }

        /// <summary>The narrow faces the managers ask each other through.</summary>
        internal Ports.AiPorts Ports { get; } = new Ports.AiPorts();

        /// <summary>The tribe's own units at this tick (read on first use in the tick): what every manager picks from.</summary>
        public Roster.OwnUnits Units
        {
            get
            {
                _units.Refresh(_view.Tick, Tribe, _view, Shared.Content);
                return _units;
            }
        }

        /// <summary>Indices of the Spells and Shaman managers' parameters (plan F15.9).</summary>
        public AiSpellParameters SpellParameters { get; }

        /// <summary>The Terrain manager's parameter indices (plan F15.9b).</summary>
        public AiTerrainParameters TerrainParameters { get; }

        /// <summary>The Transport manager's parameter indices (plan F15.10).</summary>
        public AiTransportParameters TransportParameters { get; }

        /// <summary>The strategist's parameter indices (plan F15.11a-3).</summary>
        public AiStrategyParameters StrategyParameters { get; }

        /// <summary>The tactics' parameter indices (plan F15.11b).</summary>
        public AiTacticParameters TacticParameters { get; }

        /// <summary>Goals, posture, target tribe and directives (the strategist writes it; managers follow it while it is active).</summary>
        public Strategy.StrategyState StrategyState { get; }

        /// <summary>The route planner's third tribes (scratch for <see cref="Operations.RoutePlanner"/>).</summary>
        internal Operations.RouteTransit Transit { get; } = new Operations.RouteTransit();

        /// <summary>Number of modules.</summary>
        public int ModuleCount => _modules.Length;

        /// <summary>Module in think order.</summary>
        public IAiModule ModuleAt(int slot) => _modules[slot];

        /// <inheritdoc />
        public StrategyMode Strategy { get; set; }

        /// <inheritdoc />
        public bool Enabled
        {
            get => _enabled && !Defeated;
            set
            {
                if (value == _enabled)
                {
                    return;
                }

                _enabled = value;
                Trace.Record(_view.Tick, AiModuleId.None, AiTraceKind.Enabled, 0, 0, value ? 1 : 0);
                if (!value)
                {
                    StopEverything(Context());
                }
            }
        }

        /// <summary>Length of this tribe's AI turn in ticks.</summary>
        public int TurnTicks => Parameters.Get(Frame.TurnTicks);

        /// <summary>A context for this tribe at the current tick.</summary>
        public AiContext Context() => new AiContext(this, _view, _view.Tick);

        /// <summary>The module with <paramref name="id"/>, or null.</summary>
        public IAiModule Module(AiModuleId id)
        {
            int slot = SlotOf(id);
            return slot >= 0 ? _modules[slot] : null;
        }

        /// <inheritdoc />
        public bool IsModuleEnabled(AiModuleId module)
        {
            int slot = SlotOf(module);
            return slot >= 0 && _moduleEnabled[slot];
        }

        /// <inheritdoc />
        public bool SetModuleEnabled(AiModuleId module, bool enabled)
        {
            int slot = SlotOf(module);
            if (slot < 0)
            {
                return false;
            }

            if (module == AiModuleId.Strategist)
            {
                StrategyState.Active = enabled; // managers fall back to their own rules without it
            }

            if (_moduleEnabled[slot] != enabled)
            {
                _moduleEnabled[slot] = enabled;
                Trace.Record(_view.Tick, module, AiTraceKind.ModuleEnabled, module.Value, 0, enabled ? 1 : 0);
            }

            return true;
        }

        /// <inheritdoc />
        public int GetParameter(int index) => Parameters.Get(index);

        /// <inheritdoc />
        public int SetParameter(int index, int value) => Parameters.SetInMatch(index, AiParameterLayer.Script, value);

        /// <inheritdoc />
        public void ResetParameter(int index) => Parameters.ResetTop(index);

        /// <summary>
        /// Creates a pending task if its class still has a free slot (never in <see cref="StrategyMode.Frozen"/>; standing post
        /// tasks, <see cref="AiTaskStore.IsStanding"/>, neither take nor need one, but leave maxTasks slots of the store free): Opportunistic and Maintenance work leave
        /// <c>reservedTactic</c> + <c>reservedEmergency</c> slots of <c>maxTasks</c> free, Tactic work leaves
        /// <c>reservedEmergency</c>, Emergency work may use them all. The caller fills the goal fields through
        /// <see cref="AiTaskStore.Get"/>; the handler starts it at the next task step.
        /// </summary>
        public bool TryCreateTask(AiTaskKind kind, AiPriorityClass priorityClass, AiTaskOriginKind originKind, int originId,
            out AiTaskId id)
        {
            int limit = SlotsFor(priorityClass);
            int counted = Tasks.Count - Tasks.StandingCount; // posts hold no slot
            bool standing = AiTaskStore.IsStanding(kind);
            bool full = counted >= limit;
            if (standing)
            {
                full = Tasks.StandingCount >= Tasks.Capacity - Math.Min(Parameters.Get(Frame.MaxTasks), Tasks.Capacity); // keep maxTasks slots of the store
            }

            if (!Enabled || StrategyState.Surrendered || Strategy == StrategyMode.Frozen || full || !Tasks.TryAdd(kind, priorityClass, out id))
            {
                id = AiTaskId.None;
                Trace.Record(_view.Tick, OriginModule(originKind, originId), AiTraceKind.TaskRefused, 0, 0, (int)kind, (int)priorityClass);
                return false;
            }

            ref AiTask task = ref Tasks.Get(id);
            task.OriginKind = originKind;
            task.OriginId = originId;
            task.CreatedTurn = Turn;
            IAiTaskHandler handler = _handlers.For(kind);
            int timeout = handler?.DefaultTimeoutTurns ?? 0;
            task.TimeoutTurns = timeout <= 0 ? 0 : (int)Math.Max(1, (long)timeout * Parameters.Get(Frame.TaskTimeoutPercent) / 100);
            Trace.Record(_view.Tick, OriginModule(originKind, originId), AiTraceKind.TaskCreated, id.Value, 0, (int)kind, (int)priorityClass);
            return true;
        }

        /// <inheritdoc />
        public bool CancelTask(AiTaskId id)
        {
            if (!Tasks.IsLive(id))
            {
                return false;
            }

            AiContext context = Context();
            ref AiTask task = ref Tasks.Get(id);
            if (task.Status == AiTaskStatus.Running)
            {
                _handlers.For(task.Kind)?.Cancel(ref task, context);
            }

            task.FailReason = AiFailReason.Cancelled;
            End(id.Slot, AiTaskStatus.Cancelled, context);
            return true;
        }

        /// <inheritdoc />
        public AiTaskId Attack(in AiAttackSpec spec)
        {
            if (!(Module(AiModuleId.Military) is MilitaryModule military))
            {
                return AiTaskId.None;
            }

            return military.ScriptAttack(Context(), in spec);
        }

        /// <inheritdoc />
        public bool TryGetAttackState(AiTaskId task, out Squads.SquadRole doctrine, out Squads.SquadState state, out int units)
        {
            int slot = Squads.IndexOf(task);
            if (task.IsNone || slot < 0)
            {
                doctrine = default;
                state = default;
                units = 0;
                return false;
            }

            ref Squads.Squad squad = ref Squads.At(slot);
            if (squad.State == Populous.AI.Squads.SquadState.Done
                || (squad.Role != Populous.AI.Squads.SquadRole.Assault && squad.Role != Populous.AI.Squads.SquadRole.Raid && squad.Role != Populous.AI.Squads.SquadRole.Finish))
            {
                doctrine = default;
                state = default;
                units = 0;
                return false; // ended, or not an attack (defence, mission, guard…)
            }

            doctrine = squad.Role;
            state = squad.State;
            units = Claims.CountOf(Populous.AI.Claims.ClaimOwner.ForTask(task));
            return true;
        }

        /// <inheritdoc />
        public int AddPost(in AiPostSpec spec) => AddPost(in spec, DefencePostOrigin.Script);

        /// <summary>Adds a post of <paramref name="origin"/> (the level's at match start, a script's); 0 when not valid or full.</summary>
        internal int AddPost(in AiPostSpec spec, DefencePostOrigin origin)
        {
            var post = new DefencePost { Kind = spec.Kind, Origin = origin };
            if (!(Ports.Posts is IPostRegistry posts) || !Fill(ref post, in spec))
            {
                return 0;
            }

            return posts.AddPost(Context(), in post);
        }

        /// <inheritdoc />
        public bool SetPost(int id, in AiPostSpec spec)
        {
            int index = Defence.IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            ref DefencePost post = ref Defence.At(index);
            DefencePost changed = post;
            var asked = spec;
            asked.Kind = post.Kind;
            asked.Tower = post.Tower;
            if (!Fill(ref changed, in asked))
            {
                return false;
            }

            post = changed;
            int held = Claims.Collect(ClaimOwner.ForPost(id), _postUnits);
            int fire = 0;
            for (int i = 0; i < held; i++)
            {
                if (IsFirewarrior(_postUnits[i]))
                {
                    fire++;
                }
            }

            // Fewer wanted: the extra units are free again, the type over its share first (posts plan D2).
            int war = held - fire;
            for (int i = held - 1; i >= 0 && fire + war > post.Wanted; i--)
            {
                bool isFire = IsFirewarrior(_postUnits[i]);
                bool over = isFire ? fire > post.Fire : war > post.Wanted - post.Fire;
                if (!over)
                {
                    continue;
                }

                Claims.Release(_postUnits[i]);
                if (isFire)
                {
                    fire--;
                }
                else
                {
                    war--;
                }
            }

            post.Held = (byte)(fire + war);
            return true;
        }

        /// <inheritdoc />
        public bool RemovePost(int id) => Ports.Posts is IPostRegistry posts && posts.RemovePost(Context(), id);

        /// <inheritdoc />
        public int AddBuildZone(in AiBuildZoneSpec spec)
        {
            AiBuildZoneSpec zone = spec;
            zone.Cell = _view.Map.Metrics.WrapCell(spec.Cell.X, spec.Cell.Z);
            return Base.AddZone(in zone);
        }

        /// <inheritdoc />
        public bool RemoveBuildZone(int id) => Base.RemoveZone(id);

        /// <inheritdoc />
        public bool TryGetPostState(int id, out AiPostState state, out int held)
        {
            state = AiPostState.Waiting;
            held = 0;
            int index = Defence.IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            ref readonly DefencePost post = ref Defence.At(index);
            held = Claims.CountOf(ClaimOwner.ForPost(id));
            if (held >= post.Wanted)
            {
                state = AiPostState.Staffed;
            }
            else if (held > 0)
            {
                state = AiPostState.Short;
            }
            else if (!post.Task.IsNone && Tasks.IsLive(post.Task))
            {
                state = AiPostState.OnTheWay;
            }

            return true;
        }

        // The spec's fields into `post` (its kind and origin set); false when it asks nothing valid.
        private bool Fill(ref DefencePost post, in AiPostSpec spec)
        {
            int size = _view.Map.Metrics.CellsPerSide;
            bool tower = spec.Kind == DefencePostKind.Tower;
            int units = tower ? 1 : spec.Warriors + spec.Firewarriors;
            if (spec.Warriors < 0 || spec.Firewarriors < 0 || units < 1 || units > Data.Levels.LevelPost.MaxUnits
                || spec.Relevance < -1 || spec.Relevance > 100 || (tower && !DefenceModule.IsOwnTower(Context(), spec.Tower))
                || !OnMap(spec.Cell, size) || (spec.Kind == DefencePostKind.Patrol && !OnMap(spec.To, size)))
            {
                return false;
            }

            post.Cell = spec.Cell;
            if (tower && _view.Entities.Buildings.TryRead(spec.Tower, out int towerSlot))
            {
                post.Cell = _view.Map.Metrics.CellOf(_view.Entities.Buildings.Read(towerSlot).Transform.Position); // a tower post stands on its tower
            }

            post.To = spec.Kind == DefencePostKind.Patrol ? spec.To : spec.Cell;
            post.Tower = tower ? spec.Tower : EntityId.None;
            post.Wanted = (byte)units;
            post.Fire = (byte)(tower ? 0 : spec.Firewarriors);
            post.Relevance = (byte)(spec.Relevance < 0 ? DefenceModule.DefaultRelevance(spec.Kind) : spec.Relevance);
            post.Mode = spec.Mode;
            post.Locked = spec.Locked;
            return true;
        }

        private bool IsFirewarrior(EntityId unit) =>
            _view.Entities.Units.TryRead(unit, out int slot)
            && _view.Definitions.Unit(_view.Entities.Units.Read(slot).Definition).Role == Data.Definitions.UnitRole.Firewarrior;

        private static bool OnMap(CellCoord cell, int size) => cell.X >= 0 && cell.Z >= 0 && cell.X < size && cell.Z < size;

        /// <summary>
        /// Gives <paramref name="unit"/> to the live task <paramref name="taker"/>, taking it from the task that holds it: a
        /// holder left with no unit is cancelled (it ends cleanly and its module hears <c>OnTaskEnded</c>), one that keeps
        /// other units only loses this one (a worship trip keeps its braves when the shaman goes to cast). Whether the holder
        /// may be robbed is the caller's policy (<c>ShamanModule.CanTakeForCast</c>, Military's post sweep). A defence post's
        /// unit just leaves the post (Defence sees it emptied when it keeps the post). False for a unit a script holds or a
        /// taker that is not live.
        /// </summary>
        public bool TakeUnit(EntityId unit, AiTaskId taker)
        {
            ClaimOwner owner = Claims.OwnerOf(unit);
            if (unit.IsNone || !Tasks.IsLive(taker) || owner.IsScript)
            {
                return false;
            }

            if (owner.IsPost)
            {
                Claims.Take(unit, ClaimOwner.ForTask(taker));
                return true;
            }

            AiTaskId holder = owner.Task;
            if (holder.IsNone || holder == taker)
            {
                return Claims.TryClaim(unit, ClaimOwner.ForTask(taker));
            }

            // Claimed for the taker first: the holder's module may claim again when its task ends.
            Claims.Take(unit, ClaimOwner.ForTask(taker));
            if (Tasks.IsLive(holder) && Claims.CountOf(owner) == 0)
            {
                CancelTask(holder);
            }

            return true;
        }

        /// <summary>Sees one event of the current tick (every tick, turn or not).</summary>
        internal void Observe(in SimEvent simEvent, in AiContext context)
        {
            if (simEvent.Kind == SimEventKinds.EntityDestroyed)
            {
                Claims.Release(EntityDestroyedEvent.ReadId(simEvent));
            }
            else if (simEvent.Kind == SimEventKinds.CommandRejected && CommandRejectedEvent.ReadOrigin(simEvent) == Orders.Origin)
            {
                OnRefused(simEvent, context);
            }

            for (int i = 0; i < _modules.Length; i++)
            {
                if (_moduleEnabled[i])
                {
                    _modules[i].Observe(simEvent, context);
                }
            }
        }

        /// <summary>
        /// Start of the AI's part of a tick: the unit roster is read again on first use, so a reader between two AI parts
        /// (bench, trace, spectator panel) never hands the AI a roster from before the tick's other systems ran.
        /// </summary>
        internal void BeginTick() => _units.Invalidate();

        /// <summary>One AI turn: due modules think in order, then every task advances.</summary>
        internal void Think(in AiContext context)
        {
            Turn++;
            int multiplier = Parameters.Get(Frame.ThinkMultiplier);
            bool surrendered = StrategyState.Surrendered;
            for (int i = 0; i < _modules.Length; i++)
            {
                IAiModule module = _modules[i];
                if (!_moduleEnabled[i] || (surrendered && !IsKnowledge(module.Id)))
                {
                    continue;
                }

                if (module.Id == AiModuleId.Strategist && (Strategy == StrategyMode.Script || Strategy == StrategyMode.Frozen))
                {
                    continue;
                }

                if (AiSchedule.IsModuleDue(Turn, i, AiSchedule.EffectivePeriod(module.PeriodTurns, multiplier)))
                {
                    module.Think(context);
                }
            }

            if (StrategyState.Surrendered)
            {
                // A tribe that gave up has no computer turn any more, only its last attack.
                if (Tasks.Count > 0 || Claims.Count > 0)
                {
                    StopEverything(context);
                }

                _lastAttack.Think(context);
                return;
            }

            RunTasks(context);
        }

        // The modules that only look (sight, map, threats): they go on after a surrender.
        private static bool IsKnowledge(AiModuleId id) => id.Value >= AiModuleId.Perception.Value && id.Value <= AiModuleId.Threats.Value;

        /// <summary>The tribe is out of the match: stop for good.</summary>
        internal void Defeat(in AiContext context)
        {
            if (Defeated)
            {
                return;
            }

            Defeated = true;
            Trace.Record(context.Tick, AiModuleId.None, AiTraceKind.Defeated, 0);
            StopEverything(context);
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            Tribe.AppendTo(ref hasher);
            hasher.Add(_enabled);
            hasher.Add(Defeated);
            hasher.Add((uint)Strategy);
            hasher.Add(Turn);
            SimRandomState random = Rng.GetState();
            hasher.Add(random.State);
            hasher.Add(random.Increment);
            Parameters.AppendTo(ref hasher);
            Tasks.AppendTo(ref hasher);
            Claims.AppendTo(ref hasher);
            Knowledge.AppendTo(ref hasher);
            Threats.AppendTo(ref hasher);
            Influence.AppendTo(ref hasher);
            MapFacts.AppendTo(ref hasher);
            Base.AppendTo(ref hasher);
            Wood.AppendTo(ref hasher);
            Defence.AppendTo(ref hasher);
            Squads.AppendTo(ref hasher);
            StrategyState.AppendTo(ref hasher);
            for (int i = 0; i < _modules.Length; i++)
            {
                hasher.Add((uint)_modules[i].Id.Value);
                hasher.Add(_moduleEnabled[i]);
                _modules[i].AppendTo(ref hasher);
            }
        }

        private void RunTasks(in AiContext context)
        {
            for (int slot = 0; slot < Tasks.Capacity; slot++)
            {
                if (!Tasks.IsUsed(slot))
                {
                    continue;
                }

                ref AiTask task = ref Tasks.At(slot);
                IAiTaskHandler handler = _handlers.For(task.Kind);
                AiTaskStatus status;
                if (handler == null)
                {
                    task.FailReason = AiFailReason.NoHandler;
                    status = AiTaskStatus.Failed;
                }
                else if (task.TimeoutTurns > 0 && Turn - task.CreatedTurn > task.TimeoutTurns)
                {
                    if (task.Status == AiTaskStatus.Running)
                    {
                        handler.Cancel(ref task, context);
                    }

                    task.FailReason = AiFailReason.Timeout;
                    status = AiTaskStatus.Failed;
                }
                else if (Turn < task.WaitUntilTurn)
                {
                    continue;
                }
                else if (task.Status == AiTaskStatus.Pending)
                {
                    task.StartedTurn = Turn;
                    status = handler.Start(ref task, context);
                }
                else
                {
                    status = handler.Advance(ref task, context);
                }

                if (status >= AiTaskStatus.Succeeded)
                {
                    End(slot, status, context);
                }
                else
                {
                    task.Status = status;
                }
            }
        }

        // A squad's task ends only after this many times maxRefusals refused orders.
        private const int SquadRefusalFactor = 8;

        // A refused order: wait retryTurns, doubled per refusal (2, 4, 8 turns by default); fail after maxRefusals.
        private void OnRefused(in SimEvent simEvent, in AiContext context)
        {
            AiTaskId id = Orders.TaskOf(CommandRejectedEvent.ReadSequence(simEvent));
            if (!Tasks.IsLive(id))
            {
                return;
            }

            ref AiTask task = ref Tasks.Get(id);
            task.LastRefusal = CommandRejectedEvent.ReadReason(simEvent);
            if (task.LastRefusalTick == context.Tick && task.Refusals > 0)
            {
                return; // one refusal per task per tick: a step that ordered several units counts once
            }

            task.LastRefusalTick = context.Tick;
            if (task.Refusals < byte.MaxValue)
            {
                task.Refusals++;
            }

            Trace.Record(context.Tick, OriginModule(task.OriginKind, task.OriginId), AiTraceKind.OrderRefused, id.Value, 0,
                (int)task.LastRefusal, task.Refusals);
            int squad = Squads.IndexOf(id);
            int maxRefusals = Parameters.Get(Frame.MaxRefusals);
            if (squad >= 0)
            {
                // A wave's order is one of many (a target that died or went into a building): the squad orders again after
                // a short wait (at most 8 x retryTurns) and, on WrongTarget or NotVisible, drops its target entity; only strength, the
                // objective, its timeouts or SquadRefusalFactor x maxRefusals refusals end an attack.
                ref Squad held = ref Squads.At(squad);
                held.Ordered = false;
                if (task.LastRefusal == CommandRejectReason.WrongTarget || task.LastRefusal == CommandRejectReason.NotVisible)
                {
                    held.TargetEntity = EntityId.None; // gone, or hidden by the fog of war (F13.12): pick another
                }

                maxRefusals *= SquadRefusalFactor;
                if (task.Refusals < maxRefusals)
                {
                    task.WaitUntilTurn = Turn + ((long)Parameters.Get(Frame.RetryTurns) << Math.Min(3, task.Refusals - 1));
                    return;
                }
            }

            if (task.Refusals >= maxRefusals)
            {
                if (task.Status == AiTaskStatus.Running)
                {
                    _handlers.For(task.Kind)?.Cancel(ref task, context);
                }

                task.FailReason = AiFailReason.Refused;
                End(id.Slot, AiTaskStatus.Failed, context);
                return;
            }

            int shift = Math.Min(16, task.Refusals - 1);
            task.WaitUntilTurn = Turn + ((long)Parameters.Get(Frame.RetryTurns) << shift);
        }

        // Ends the task in slot: status, claims back, report to its origin, then the slot is free.
        private void End(int slot, AiTaskStatus status, in AiContext context)
        {
            ref AiTask task = ref Tasks.At(slot);
            task.Status = status;
            AiTaskId id = task.Id;
            Claims.ReleaseAll(ClaimOwner.ForTask(id));
            AiModuleId origin = OriginModule(task.OriginKind, task.OriginId);
            Trace.Record(context.Tick, origin, AiTraceKind.TaskEnded, id.Value, 0, (int)status, (int)task.FailReason);
            if (!origin.IsNone)
            {
                int owner = SlotOf(origin);
                if (owner >= 0)
                {
                    _modules[owner].OnTaskEnded(task, context);
                }
            }

            Tasks.Remove(id);
        }

        // Cancels every task. Called once the AI is off or defeated, so TryCreateTask refuses new tasks and a module that
        // re-queues work from OnTaskEnded cannot leave one behind; the outer loop is a guard for tasks made in between.
        private void StopEverything(in AiContext context)
        {
            for (int pass = 0; pass < 4 && Tasks.Count > 0; pass++)
            {
                for (int slot = 0; slot < Tasks.Capacity; slot++)
                {
                    if (Tasks.IsUsed(slot))
                    {
                        CancelTask(Tasks.At(slot).Id);
                    }
                }
            }

            Claims.Clear();
        }

        private int SlotsFor(AiPriorityClass priorityClass)
        {
            int max = Math.Min(Parameters.Get(Frame.MaxTasks), Tasks.Capacity);
            int emergency = Parameters.Get(Frame.ReservedEmergency);
            int tactic = Parameters.Get(Frame.ReservedTactic);
            switch (priorityClass)
            {
                case AiPriorityClass.Emergency:
                    return max;
                case AiPriorityClass.Tactic:
                    return max - emergency;
                default:
                    return max - emergency - tactic;
            }
        }

        private int SlotOf(AiModuleId id)
        {
            for (int i = 0; i < _modules.Length; i++)
            {
                if (_modules[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private static AiModuleId OriginModule(AiTaskOriginKind kind, int originId) =>
            kind == AiTaskOriginKind.Module && originId > 0 && originId <= ushort.MaxValue ? new AiModuleId((ushort)originId) : AiModuleId.None;

        /// <summary>Layout version of one AI's saved state (<see cref="WriteState"/>; 2 = squads' escaped person, huntRemnant;
        /// 3 = the strategy's surrender tick; 4 = threats' territory, warning and intruders; 5 = parameters by id; 6 = where the last big spells fell).</summary>
        internal const ushort SaveVersion = 6;

        /// <summary>The layout that saves the parameters by id (<see cref="AiParameters.ReadState(StateReader, ushort)"/>).</summary>
        internal const ushort ParametersByIdVersion = 5;

        /// <summary>Oldest layout <see cref="ReadState"/> still reads (1: squads without the escaped person).</summary>
        internal const ushort OldestSaveVersion = 1;

        /// <summary>
        /// Writes this AI's state (plan F17.3 S.4), by hand, every field that changes during a match. Wiring, catalogs and
        /// parameter ids are fixed at build; the unit roster (<c>_units</c>, read again on the next tick's first use) and the
        /// decision trace (never changes a decision) are not saved.
        /// </summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_enabled);
            writer.Add(Turn);
            writer.Add(Defeated);
            writer.Add(Character?.Id ?? string.Empty);
            writer.Add(Skill);
            writer.Add((byte)Strategy);
            SimRandomState random = Rng.GetState();
            writer.Add(random.State);
            writer.Add(random.Increment);
            Parameters.WriteState(writer);
            Tasks.WriteState(writer);
            Claims.WriteState(writer);
            Orders.WriteState(writer);
            Knowledge.WriteState(writer);
            Capabilities.WriteState(writer);
            Valuation.WriteState(writer);
            Threats.WriteState(writer);
            Territory.WriteState(writer);
            Influence.WriteState(writer);
            MapFacts.WriteState(writer);
            Base.WriteState(writer);
            Wood.WriteState(writer);
            Defence.WriteState(writer);
            writer.AddArray(_postUnits);
            Squads.WriteState(writer);
            StrategyState.WriteState(writer);
            Transit.WriteState(writer);
            writer.Add(_modules.Length);
            for (int i = 0; i < _modules.Length; i++)
            {
                writer.Add(_modules[i].Id);
                writer.Add(_moduleEnabled[i]);
                writer.BeginBlock("module", 1);
                _modules[i].WriteState(writer);
                writer.EndBlock();
            }
        }

        /// <summary>
        /// Overwrites the state with what <see cref="WriteState"/> wrote. The modules must be the same, in the same order
        /// (they come from the match setup, mods included): a missing or different one refuses the load.
        /// </summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            ReadingVersion = version;
            try
            {
                ReadStateFields(reader, version);
            }
            finally
            {
                ReadingVersion = SaveVersion;
            }
        }

        private void ReadStateFields(StateReader reader, ushort version)
        {
            _enabled = reader.ReadBool();
            Turn = reader.ReadLong();
            Defeated = reader.ReadBool();
            string character = reader.ReadString();
            Character = character.Length == 0 ? null : _setup.Characters.Find(character)
                ?? throw new StateFormatException("AI character '" + character + "' is not in this game's content");
            Skill = reader.ReadInt();
            Strategy = (StrategyMode)reader.ReadByte();
            ulong state = reader.ReadULong();
            Rng.SetState(new SimRandomState(state, reader.ReadULong()));
            Parameters.ReadState(reader, version);
            Tasks.ReadState(reader);
            Claims.ReadState(reader);
            Orders.ReadState(reader);
            Knowledge.ReadState(reader);
            Capabilities.ReadState(reader);
            Valuation.ReadState(reader);
            Threats.ReadState(reader, version);
            if (version >= 4)
            {
                Territory.ReadState(reader);
            }
            else
            {
                Territory.Invalidate();
            }
            Influence.ReadState(reader);
            MapFacts.ReadState(reader);
            Base.ReadState(reader);
            Wood.ReadState(reader);
            Defence.ReadState(reader);
            reader.ReadArray(_postUnits.AsSpan());
            Squads.ReadState(reader, version);
            StrategyState.ReadState(reader, version);
            Transit.ReadState(reader);
            // Modules by id. A save of another build (hashes not verified) may lack a module added since (it keeps its built
            // state) or have one removed since (skipped); in the same build the modules must be the same, in the same order.
            int modules = reader.ReadCount(ushort.MaxValue);
            for (int n = 0; n < modules; n++)
            {
                AiModuleId id = reader.ReadAiModuleId();
                int i = n < _modules.Length && _modules[n].Id == id ? n : ModuleIndex(id);
                if (i < 0 || (reader.VerifyHashes && i != n))
                {
                    if (reader.VerifyHashes)
                    {
                        throw new StateFormatException("the saved AI module " + id.Value + " is missing (a mod not loaded?)");
                    }

                    reader.ReadBool();
                    reader.SkipBlock("module");
                    continue;
                }

                _moduleEnabled[i] = reader.ReadBool();
                reader.EnterBlock("module", 1);
                _modules[i].ReadState(reader);
                reader.LeaveBlock();
            }

            if (reader.VerifyHashes && modules != _modules.Length)
            {
                throw new StateFormatException("the AI has " + _modules.Length + " modules, the save " + modules);
            }

            _units.Invalidate();
        }

        private int ModuleIndex(AiModuleId id)
        {
            for (int i = 0; i < _modules.Length; i++)
            {
                if (_modules[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
