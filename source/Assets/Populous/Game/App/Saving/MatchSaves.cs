using System;
using System.Collections.Generic;
using Populous.AI;
using Populous.App.Matches;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Replays;
using Populous.Data.Saving;
using Populous.Data.Skirmish;
using Populous.Data.Timing;
using Populous.Simulation;
using Populous.Simulation.Matches;
using Populous.Simulation.Saving;

namespace Populous.App.Saving
{
    /// <summary>
    /// Turns a running match into a <see cref="SaveDocument"/> and back (plan F17.3 S.5/S.6). Loading builds a new match
    /// from the saved setup exactly as a new game would (<see cref="MatchFactory.Create"/>), then overwrites it with the
    /// saved state, which checks the world and AI hashes. Engine-free: the pictures come in through <see cref="SaveContext"/>.
    /// </summary>
    public static class MatchSaves
    {
        /// <summary>The save of <paramref name="match"/> now (between two ticks), at real time <paramref name="nowUtc"/>.</summary>
        public static SaveDocument Capture(Match match, SaveContext context, DateTime nowUtc)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            MatchSetup setup = match.Setup;
            var save = new SaveDocument
            {
                State = MatchSaving.Capture(match),
                Level = setup.Level,
                Setup = new ReplayHeader(context.GameVersion, setup.Level.Id, setup.LevelHash, setup.Seed, setup.Rate.TicksPerSecond,
                    setup.CheatsAllowed, setup.Options.SelectionBoxMaxSideUnits, setup.Looks, setup.Skirmish, context.Spectating),
                Match = new SaveMatchData
                {
                    LocalTribe = context.LocalTribe,
                    Spectating = context.Spectating,
                    AiSeats = context.AiSeats == null ? null : new List<AiSeat>(context.AiSeats),
                },
            };
            if (context.Replay != null && context.Replay.IsRecording)
            {
                save.Replay = context.Replay.Snapshot();
            }

            for (int i = 0; i < context.Parts.Count; i++)
            {
                IMatchSavePart part = context.Parts[i];
                save.AppParts[part.PartId] = part.Save();
            }

            if (context.Stats != null && !save.AppParts.ContainsKey(context.Stats.PartId))
            {
                save.AppParts[context.Stats.PartId] = context.Stats.Save();
            }

            save.Header = HeaderOf(match, context, nowUtc);
            return save;
        }

        /// <summary>The header of a save of <paramref name="match"/> (tribes, rules, hashes, pictures, samples).</summary>
        public static SaveHeader HeaderOf(Match match, SaveContext context, DateTime nowUtc)
        {
            MatchSetup setup = match.Setup;
            World world = (World)match.View;
            LevelDefinition level = setup.Level;
            SkirmishSetup skirmish = setup.Skirmish;
            var header = new SaveHeader
            {
                Title = context.Title ?? string.Empty,
                Note = context.Note ?? string.Empty,
                Origin = context.Origin,
                Kind = SaveKind.Level,
                Mode = context.Mode,
                CreatedUtcTicks = nowUtc.Ticks,
                SavedUtcTicks = nowUtc.Ticks,
                PlayTicks = world.Tick,
                TicksPerSecond = setup.Rate.TicksPerSecond,
                LevelId = level.Id ?? string.Empty,
                LevelName = string.IsNullOrEmpty(context.LevelName) ? level.Name ?? string.Empty : context.LevelName,
                WorldId = level.World ?? string.Empty,
                MapSize = level.Heights.Side,
                MapSource = MapSourceOf(level, skirmish),
                GameVersion = context.GameVersion ?? string.Empty,
                ContentFingerprint = context.ContentFingerprint ?? string.Empty,
                Build = context.Build ?? string.Empty,
                WorldHash = world.ComputeHash(),
                AiHash = AiOf(match)?.ComputeHash() ?? 0,
                Minimap = context.Minimap,
                Screenshot = context.Screenshot,
                Rules = new SaveRules
                {
                    SpecialSpell = skirmish != null ? Name(skirmish.Availability.Special) : string.Empty,
                    StartMana = skirmish?.StartMana ?? 0,
                    MaxPopulation = skirmish?.MaxPopulation ?? 0,
                    Fog = (level.Rules & LevelRules.Exploration) != 0,
                    LineOfSight = (level.Rules & LevelRules.LineOfSight) != 0,
                },
            };
            for (int i = 0; i < context.Mods.Count; i++)
            {
                header.Mods.Add(context.Mods[i]);
            }

            int defaultLives = setup.Definitions.SpellRules.Lives;
            for (int i = 0; i < TribeId.MaxTribes; i++)
            {
                TribeId tribe = TribeId.FromIndex(i);
                ref Populous.Simulation.Tribes.TribeEconomyState state = ref world.Tribes[tribe];
                if (!state.InPlay)
                {
                    continue;
                }

                int levelLives = world.Tribes.ShamanLives(tribe);
                int lives = levelLives > 0 ? levelLives : defaultLives;
                AiSeat? seat = SeatOf(context.AiSeats, tribe);
                header.Tribes.Add(new SaveTribeSummary
                {
                    Tribe = tribe.Raw,
                    Colour = setup.Looks.Get(tribe).ColourId ?? string.Empty,
                    Shaman = setup.Looks.Get(tribe).ShamanDesign.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Human = !context.Spectating && tribe.Raw == context.LocalTribe,
                    Character = seat?.Character ?? string.Empty,
                    Skill = seat?.Skill ?? string.Empty,
                    Team = TeamOf(skirmish, tribe),
                    Population = state.People,
                    Buildings = state.Buildings,
                    ShamanLives = lives > 0 ? Math.Max(0, lives - world.ShamanLife.Deaths(tribe)) : -1,
                    Alive = !state.Defeated,
                });
                if (context.Stats != null)
                {
                    header.PopulationSamples.Add(context.Stats.Downsampled(tribe, SaveHeader.MaxSamples));
                }
            }

            return header;
        }

        /// <summary>The setup a save's match is built with: the saved level, seed, rate, cheats, options, looks and skirmish, and the AI.</summary>
        /// <exception cref="InvalidOperationException">The save has no level, setup or match data.</exception>
        public static MatchSetup SetupFor(SaveDocument save, GameDefinitions definitions, AiSetup ai, out AiExtension extension)
        {
            if (save == null)
            {
                throw new ArgumentNullException(nameof(save));
            }

            if (save.Level == null || save.Setup == null || save.Match == null)
            {
                throw new InvalidOperationException("the save has no level to load (a solar-system save)");
            }

            ReplayHeader saved = save.Setup;
            var setup = new MatchSetup(save.Level, definitions, saved.Seed, new TickRate(saved.TicksPerSecond), saved.CheatsAllowed,
                new MatchOptions(saved.SelectionBoxMaxSideUnits), saved.Looks)
            {
                Skirmish = saved.Skirmish,
            };
            extension = null;
            if (ai != null)
            {
                extension = save.Match.AiSeats != null
                    ? new AiExtension(ai, save.Match.AiSeats)
                    : new AiExtension(ai, save.Match.Spectating ? AiExtension.AllTribes(save.Level) : null);
                setup.Extensions = new IMatchExtension[] { extension };
            }

            return setup;
        }

        /// <summary>
        /// The match of <paramref name="save"/>: built from its setup, then restored, older layouts converted. Throws when the
        /// state is bad (<see cref="Populous.Core.Serialization.StateFormatException"/>); with <paramref name="verifyHashes"/>
        /// (a save of this very build and content, <see cref="SaveEnvironment.IsSameBuild"/>) also when the level changed while
        /// saved (<see cref="InvalidOperationException"/>) or the match does not hash as saved. A save of another build loads
        /// without those checks (it hashes otherwise once converted or run with other rules). Nothing is left half-loaded.
        /// </summary>
        public static Match Load(SaveDocument save, GameDefinitions definitions, AiSetup ai, ILog log, out AiExtension extension,
            bool verifyHashes = true)
        {
            MatchSetup setup = SetupFor(save, definitions, ai, out extension);
            if (save.State == null)
            {
                throw new InvalidOperationException("the save has no match state");
            }

            if (verifyHashes && setup.LevelHash != save.Setup.LevelHash)
            {
                throw new InvalidOperationException("the saved level does not hash as when it was saved");
            }

            Match match = MatchFactory.Create(setup, log);
            MatchSaving.Restore(match, save.State, verifyHashes);
            if (!verifyHashes)
            {
                SkirmishCapUpgrade.Apply(match);
                return match;
            }

            uint world = match.View.ComputeHash();
            if (save.Header != null && world != save.Header.WorldHash)
            {
                throw new Populous.Core.Serialization.StateFormatException(
                    "the world hashes " + world.ToString("x8") + ", the header says " + save.Header.WorldHash.ToString("x8"));
            }

            uint aiHash = AiOf(match)?.ComputeHash() ?? 0;
            if (save.Header != null && aiHash != save.Header.AiHash)
            {
                throw new Populous.Core.Serialization.StateFormatException(
                    "the AI hashes " + aiHash.ToString("x8") + ", the header says " + save.Header.AiHash.ToString("x8"));
            }

            return match;
        }

        /// <summary>
        /// Whether a save that failed with <paramref name="error"/> is loaded again without its hashes. A save of this very build
        /// (<paramref name="checkedHashes"/>) must restore as it was saved: the editor and development builds
        /// (<paramref name="developer"/>) refuse one that does not, to find the fault; a player never loses a save that can be read.
        /// </summary>
        public static bool LoadsAgainUnchecked(Exception error, bool checkedHashes, bool developer) =>
            checkedHashes && !developer && (error is Populous.Core.Serialization.StateFormatException || error is InvalidOperationException);

        /// <summary>
        /// Hands every part its saved bytes. A part the save does not have keeps its defaults; a broken part is skipped and
        /// named in the result (the match itself already loaded).
        /// </summary>
        public static IReadOnlyList<string> LoadParts(SaveDocument save, IReadOnlyList<IMatchSavePart> parts)
        {
            var failed = new List<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                IMatchSavePart part = parts[i];
                if (!save.AppParts.TryGetValue(part.PartId, out byte[] bytes))
                {
                    continue;
                }

                try
                {
                    part.Load(bytes);
                }
                catch (Exception e) when (e is Populous.Core.Serialization.StateFormatException || e is Populous.Data.Content.ContentFormatException
                    || e is ArgumentException || e is InvalidOperationException)
                {
                    failed.Add(part.PartId + ": " + e.Message);
                }
            }

            return failed;
        }

        /// <summary>The AI system of <paramref name="match"/>, or null.</summary>
        public static AiSystem AiOf(Match match)
        {
            for (int i = 0; i < match.Loop.SystemCount; i++)
            {
                if (match.Loop.SystemAt(i) is AiSystem ai)
                {
                    return ai;
                }
            }

            return null;
        }

        private static string MapSourceOf(LevelDefinition level, SkirmishSetup skirmish)
        {
            if (skirmish?.Map?.Procedural is Populous.Data.Generation.ProceduralMapSpec spec)
            {
                return "procedural:" + spec.TypeId + ":" + spec.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return "level:" + (skirmish?.Map?.LevelId ?? level.Id ?? string.Empty);
        }

        private static AiSeat? SeatOf(IReadOnlyList<AiSeat> seats, TribeId tribe)
        {
            if (seats == null)
            {
                return null;
            }

            for (int i = 0; i < seats.Count; i++)
            {
                if (seats[i].Tribe == tribe)
                {
                    return seats[i];
                }
            }

            return null;
        }

        private static int TeamOf(SkirmishSetup skirmish, TribeId tribe)
        {
            if (skirmish == null)
            {
                return 0;
            }

            for (int i = 0; i < skirmish.Seats.Count; i++)
            {
                if (skirmish.Seats[i].Seat == tribe.Raw)
                {
                    return skirmish.Seats[i].Team;
                }
            }

            return 0;
        }

        private static string Name(SpecialSpellChoice choice) => choice switch
        {
            SpecialSpellChoice.Bloodlust => "bloodlust",
            SpecialSpellChoice.Teleport => "teleport",
            SpecialSpellChoice.Armageddon => "armageddon",
            SpecialSpellChoice.Drawn => "drawn",
            _ => string.Empty,
        };
    }
}
