using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Levels;
using Populous.Simulation.Matches;

namespace Populous.AI
{
    /// <summary>
    /// Adds the computer AI to a match (<see cref="MatchSetup.Extensions"/>): one <see cref="TribeAi"/> for every tribe the
    /// level marks <see cref="TribeControl.Computer"/> (or the tribes given explicitly), in an <see cref="AiSystem"/>
    /// appended after the standard systems. Use one instance per match: <see cref="System"/> is the last one attached.
    /// </summary>
    public sealed class AiExtension : IMatchExtension
    {
        private readonly AiSetup _setup;
        private readonly IReadOnlyList<TribeId> _tribes;
        private readonly bool? _fog;
        private readonly IReadOnlyList<Populous.Data.Skirmish.AiSeat> _seats;

        /// <summary>
        /// AI for the level's computer tribes, or for <paramref name="tribes"/> when given; <paramref name="fog"/> overrides the
        /// level's fog-of-war rule for the AI (tests, skirmish setups).
        /// </summary>
        public AiExtension(AiSetup setup, IReadOnlyList<TribeId> tribes = null, bool? fog = null)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _tribes = tribes;
            _fog = fog;
        }

        /// <summary>
        /// AI for the computer seats of a skirmish (plan F19.5.7, P2): each tribe with its character (null = drawn as
        /// today) and skill preset (difficulty.json id; unknown = the reference skill).
        /// </summary>
        public AiExtension(AiSetup setup, IReadOnlyList<Populous.Data.Skirmish.AiSeat> seats, bool? fog = null)
            : this(setup, TribesOf(seats), fog)
        {
            _seats = seats;
        }

        /// <summary>The characters <see cref="AiDebugOp.SetCharacter"/> indexes (the setup's catalogue).</summary>
        public Populous.Data.AI.AiCharacterCatalog Characters => _setup.Characters;

        /// <summary>The system created by the last <see cref="Attach"/>.</summary>
        public AiSystem System { get; private set; }

        /// <inheritdoc />
        public void Attach(MatchExtensionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IReadOnlyList<TribeId> tribes = _tribes ?? ComputerTribes(context.Setup.Level);
            bool fog = _fog ?? (context.Setup.Level.Rules & (LevelRules.Exploration | LevelRules.LineOfSight)) != 0;
            System = new AiSystem(_setup, context.View, context.Events, context.Commands, context.Setup.Seed, tribes, fog, context.Log,
                context.FogCheats);
            context.AddSystem(System);
            context.AddDebugTarget(AiDebugTarget.Id, new AiDebugTarget(System, _setup.Characters)); // the console's ai.* (PR A)
            ApplySeats();
            AddLevelPosts(context.Setup.Level, System);
        }

        private void ApplySeats()
        {
            for (int i = 0; _seats != null && i < _seats.Count; i++)
            {
                Populous.Data.Skirmish.AiSeat seat = _seats[i];
                TribeAi ai = System.For(seat.Tribe);
                if (ai == null)
                {
                    continue;
                }

                Populous.Data.AI.AiCharacter character = seat.Character == null ? null : _setup.Characters.Find(seat.Character);
                if (character != null)
                {
                    ai.SetCharacter(character);
                }

                if (seat.Skill != null && _setup.Skills != null && _setup.Skills.TryPreset(seat.Skill, out int skill))
                {
                    ai.SetSkill(skill);
                }
            }
        }

        private static IReadOnlyList<TribeId> TribesOf(IReadOnlyList<Populous.Data.Skirmish.AiSeat> seats)
        {
            var tribes = new TribeId[seats?.Count ?? 0];
            for (int i = 0; i < tribes.Length; i++)
            {
                tribes[i] = seats[i].Tribe;
            }

            return tribes;
        }

        // The guards and patrols the level gives each AI tribe (posts plan D4), as Level posts the AI staffs like its own.
        private static void AddLevelPosts(LevelDefinition level, AiSystem system)
        {
            for (int t = 0; t < level.Tribes.Count; t++)
            {
                LevelTribe tribe = level.Tribes[t];
                TribeAi ai = system.For(tribe.Id);
                for (int p = 0; ai != null && p < tribe.Posts.Count; p++)
                {
                    LevelPost post = tribe.Posts[p];
                    var spec = new Operations.AiPostSpec
                    {
                        Kind = post.Kind == LevelPostKind.Patrol ? Operations.DefencePostKind.Patrol : Operations.DefencePostKind.Guard,
                        Cell = post.Cell,
                        To = post.To,
                        Warriors = post.Warriors,
                        Firewarriors = post.Firewarriors,
                        Mode = (Operations.DefencePostMode)(byte)post.Mode,
                        Relevance = post.Relevance,
                        Locked = post.Locked,
                    };
                    ai.AddPost(in spec, Operations.DefencePostOrigin.Level);
                }
            }
        }

        /// <summary>The tribes <paramref name="level"/> gives to the computer.</summary>
        public static IReadOnlyList<TribeId> ComputerTribes(LevelDefinition level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            var tribes = new List<TribeId>(level.Tribes.Count);
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                if (level.Tribes[i].Control == TribeControl.Computer)
                {
                    tribes.Add(level.Tribes[i].Id);
                }
            }

            return tribes;
        }

        /// <summary>
        /// Every playable tribe of <paramref name="level"/>, whatever its control: the AI of an all-computer match (the viewer's
        /// spectator mode, skirmish benches).
        /// </summary>
        public static IReadOnlyList<TribeId> AllTribes(LevelDefinition level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            var tribes = new List<TribeId>(level.Tribes.Count);
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                if (!level.Tribes[i].Id.IsNeutral)
                {
                    tribes.Add(level.Tribes[i].Id);
                }
            }

            return tribes;
        }
    }
}
