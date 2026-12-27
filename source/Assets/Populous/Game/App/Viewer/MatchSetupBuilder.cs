using System.Collections.Generic;
using Populous.App.Content;
using Populous.Core.Diagnostics;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Timing;
using Populous.Simulation.Matches;
using Debug = UnityEngine.Debug;

namespace Populous.App.Viewer
{
    /// <summary>
    /// Builds the viewer's matches (out of <see cref="LevelViewerBootstrap"/>): reads the baked game definitions and AI content
    /// once, resolves the tribes' looks (shipped defaults, the level's and the debug panel's overrides) and creates a
    /// <see cref="Match"/> for a level, a spectated level, a skirmish setup or a save, with the AI attached. Owns no view; the
    /// bootstrap runs and shows what it builds.
    /// </summary>
    internal sealed class MatchSetupBuilder
    {
        private readonly ILog _log;
        private readonly Populous.Data.Looks.TribeLookOverride[] _lookOverrides = new Populous.Data.Looks.TribeLookOverride[Populous.Core.Identity.TribeId.MaxTribes];
        private Populous.Data.Appearance.TribeColours _tribeColours;
        private bool _tribeColoursRead;
        private GameDefinitions _definitions;
        private Populous.AI.AiSetup _aiSetup;
        private Populous.Data.Generation.MapTypeCatalog _mapTypes;
        private bool _mapTypesRead;
        private string[] _mapTypeIds;
        private string[] _colourIds;

        /// <summary>A builder logging to <paramref name="log"/>; nothing is read until <see cref="ReadContent"/>.</summary>
        public MatchSetupBuilder(ILog log) => _log = log;

        /// <summary>The baked game definitions; null when missing or malformed (logged).</summary>
        public GameDefinitions Definitions => _definitions;

        /// <summary>The AI setup the matches are built with; null when its content is missing (computer tribes stay idle).</summary>
        public Populous.AI.AiSetup AiSetup => _aiSetup;

        /// <summary>The debug panel's per-tribe look overrides (F19.4.5), by tribe index; edited in place.</summary>
        public Populous.Data.Looks.TribeLookOverride[] LookOverrides => _lookOverrides;

        /// <summary>The colours manifest, or null when missing or malformed (logged); read once.</summary>
        public Populous.Data.Appearance.TribeColours Colours => ColoursOnce();

        /// <summary>The colour ids of the colours manifest (empty without it).</summary>
        public IReadOnlyList<string> ColourIds
        {
            get
            {
                if (_colourIds == null)
                {
                    Populous.Data.Appearance.TribeColours colours = ColoursOnce();
                    _colourIds = new string[colours != null ? colours.Count : 0];
                    for (int i = 0; i < _colourIds.Length; i++)
                    {
                        _colourIds[i] = colours[i].Id;
                    }
                }

                return _colourIds;
            }
        }

        /// <summary>The ids of the procedural map types (empty without them).</summary>
        public IReadOnlyList<string> MapTypeIds
        {
            get
            {
                Populous.Data.Generation.MapTypeCatalog types = MapTypesOnce();
                if (types == null)
                {
                    return System.Array.Empty<string>();
                }

                if (_mapTypeIds == null)
                {
                    _mapTypeIds = new string[types.Types.Count];
                    for (int i = 0; i < _mapTypeIds.Length; i++)
                    {
                        _mapTypeIds[i] = types.Types[i].Id;
                    }
                }

                return _mapTypeIds;
            }
        }

        /// <summary>Reads the baked game definitions and the AI content (each missing part is logged, not thrown).</summary>
        public void ReadContent()
        {
            try
            {
                _definitions = BakedContentReader.ReadDefinitions();
            }
            catch (System.IO.IOException e)
            {
                Debug.LogWarning("[LevelViewer] no baked game definitions (" + e.Message + "): run Populous > Bake content.");
            }
            catch (ContentFormatException e)
            {
                Debug.LogWarning("[LevelViewer] malformed baked game definitions (" + e.Message + "): run Populous > Bake content.");
            }

            LoadAi();
        }

        // F4.3: a running match; the seed comes from the clock here, in the app (the simulation never reads it).
        // Cheats only in the editor and development builds (first-release plan Q1): a release player refuses them.
        // F15.5c: the level's computer tribes play with the AI when its parameters are baked.
        // F15.12: spectate = every tribe of the level plays with the AI and the local player only watches.

        /// <summary>
        /// A match of <paramref name="level"/> with the AI attached (<paramref name="ai"/>, null without AI content);
        /// <paramref name="spectating"/>: every tribe is played by the computer.
        /// </summary>
        public Match Build(LevelDefinition level, bool spectate, Populous.Data.Skirmish.SkirmishSetup skirmish,
            IReadOnlyList<Populous.Data.Skirmish.AiSeat> aiSeats, ulong? seed, out Populous.AI.AiExtension ai, out bool spectating)
        {
            var setup = new MatchSetup(level, _definitions, seed ?? unchecked((ulong)System.DateTime.UtcNow.Ticks), TickRate.Default,
                cheatsAllowed: Populous.Core.Diagnostics.DevBuild.Enabled, looks: LooksFor(level)) { Skirmish = skirmish };
            ai = null;
            if (_aiSetup != null)
            {
                ai = aiSeats != null
                    ? new Populous.AI.AiExtension(_aiSetup, aiSeats)
                    : new Populous.AI.AiExtension(_aiSetup, spectate ? Populous.AI.AiExtension.AllTribes(level) : null);
                setup.Extensions = new IMatchExtension[] { ai };
            }

            Match match = MatchFactory.Create(setup, _log);
            spectating = (spectate || (aiSeats != null && !HasHuman(level))) && ai != null;
            return match;
        }

        /// <summary>
        /// The match of the save at <paramref name="path"/>, built from its setup and restored; null with
        /// <paramref name="error"/> (for the status line) when the save is refused or broken.
        /// </summary>
        public Match LoadSave(string path, ViewerSaves saves, out Populous.Data.Saving.SaveDocument save, out Populous.AI.AiExtension ai,
            out string error) => LoadSave(path, saves, true, out save, out ai, out error);

        private Match LoadSave(string path, ViewerSaves saves, bool checkHashes, out Populous.Data.Saving.SaveDocument save,
            out Populous.AI.AiExtension ai, out string error)
        {
            bool hashesChecked = false;
            save = null;
            ai = null;
            error = null;
            if (_definitions == null)
            {
                error = "no game definitions (bake the content)";
                return null;
            }

            try
            {
                save = Saving.SaveFiles.Read(path);
                Populous.Data.Saving.SaveCompatibility compatibility =
                    saves.Compatibility(save.Header, Populous.Data.Saving.SaveSerializer.FormatVersion);
                if (compatibility != Populous.Data.Saving.SaveCompatibility.Ok)
                {
                    error = "Save not loaded (" + compatibility + "): " + System.IO.Path.GetFileName(path);
                    return null;
                }

                bool sameBuild = checkHashes && Saving.SaveEnvironment.IsSameBuild(save.Header);
                hashesChecked = sameBuild;
                if (!sameBuild && checkHashes)
                {
                    _log.Info("saves", "loading a save of another build or other content (converted, hashes not checked): " + System.IO.Path.GetFileName(path));
                }

                return Saving.MatchSaves.Load(save, _definitions, _aiSetup, _log, out ai, sameBuild);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException || e is ContentFormatException
                || e is Populous.Core.Serialization.StateFormatException || e is System.InvalidOperationException || e is System.ArgumentException
                // a converted save of another build with data this build does not expect: refused, not a crash
                || e is System.IndexOutOfRangeException || e is System.NullReferenceException
                || e is System.Collections.Generic.KeyNotFoundException || e is System.InvalidCastException || e is System.OverflowException)
            {
                if (Saving.MatchSaves.LoadsAgainUnchecked(e, hashesChecked, Populous.Core.Diagnostics.DevBuild.Enabled))
                {
                    _log.Warning("saves", "a save of this build does not restore as it was saved, loading it without the check: " + e.Message);
                    return LoadSave(path, saves, false, out save, out ai, out error);
                }

                _log.Warning("saves", "save not loaded: " + System.IO.Path.GetFileName(path) + ": " + e);
                error = "Save not loaded: " + e.Message;
                return null;
            }
        }

        internal static bool HasHuman(LevelDefinition level)
        {
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                if (level.Tribes[i].Control == TribeControl.Human)
                {
                    return true;
                }
            }

            return false;
        }

        public Populous.Data.Generation.MapTypeCatalog MapTypesOnce()
        {
            if (_mapTypesRead)
            {
                return _mapTypes;
            }

            _mapTypesRead = true;
            try
            {
                _mapTypes = BakedContentReader.ReadMapTypes();
            }
            catch (System.IO.FileNotFoundException)
            {
                _log.Warning("viewer", "no map types: run Populous > Bake content");
            }
            catch (ContentFormatException e)
            {
                _log.Warning("viewer", "map types: " + e.Message);
            }

            return _mapTypes;
        }

        // F19.4: the tribes' looks of a match: shipped defaults, then the level's overrides; classic when the content is missing
        // or does not resolve (logged), so a bad look never stops the viewer.
        public Populous.Data.Looks.MatchTribeLooks LooksFor(LevelDefinition level)
        {
            Populous.Data.Appearance.TribeColours colours = ColoursOnce();
            if (colours == null)
            {
                return null;
            }

            try
            {
                return Populous.Data.Looks.TribeLookResolver.Resolve(BakedContentReader.ReadTribesAppearance(), colours, level, SetupLooks());
            }
            catch (System.IO.FileNotFoundException)
            {
                return null;
            }
            catch (ContentFormatException e)
            {
                _log.Warning("match", "tribe looks: " + e.Message + " (classic looks used)");
                return null;
            }
        }

        // F19.4.5: the debug panel's per-tribe overrides (the setup's, over the level's), or null when there are none.
        private System.Collections.Generic.Dictionary<Populous.Core.Identity.TribeId, Populous.Data.Looks.TribeLookOverride> SetupLooks()
        {
            System.Collections.Generic.Dictionary<Populous.Core.Identity.TribeId, Populous.Data.Looks.TribeLookOverride> setup = null;
            for (int i = 0; i < _lookOverrides.Length; i++)
            {
                if (_lookOverrides[i] != null && !_lookOverrides[i].IsEmpty)
                {
                    setup ??= new System.Collections.Generic.Dictionary<Populous.Core.Identity.TribeId, Populous.Data.Looks.TribeLookOverride>();
                    setup[Populous.Core.Identity.TribeId.FromIndex(i)] = _lookOverrides[i];
                }
            }

            return setup;
        }

        // The colours manifest, read once (null when missing or malformed: logged).
        public Populous.Data.Appearance.TribeColours ColoursOnce()
        {
            if (!_tribeColoursRead)
            {
                _tribeColoursRead = true;
                try
                {
                    _tribeColours = BakedContentReader.ReadTribeColours();
                }
                catch (System.IO.FileNotFoundException)
                {
                    _tribeColours = null;
                }
                catch (ContentFormatException e)
                {
                    _log.Warning("match", "tribe colours: " + e.Message + " (the art's own colours used)");
                    _tribeColours = null;
                }
            }

            return _tribeColours;
        }

        // The opening templates are optional: without them the AI plays with no opening.
        private static Populous.Data.AI.AiOpeningCatalog ReadAiOpenings()
        {
            try
            {
                return BakedContentReader.ReadAiOpenings();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[LevelViewer] no usable AI openings (" + e.Message + "): the AI plays without them.");
                return null;
            }
        }

        // The difficulty curves are optional: without them every skill plays like the reference (128).
        private static Populous.Data.AI.AiSkillCatalog ReadAiDifficulty()
        {
            try
            {
                return BakedContentReader.ReadAiDifficulty();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[LevelViewer] no usable AI difficulty (" + e.Message + "): every skill plays like normal.");
                return null;
            }
        }

        // The inspector's catalog is optional: without it the inspector lists the parameters ungrouped and explains no wait.
        internal static Populous.Data.AI.AiInspectorCatalog ReadAiInspector()
        {
            try
            {
                return BakedContentReader.ReadAiInspector();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[LevelViewer] no usable AI inspector catalog (" + e.Message + "): parameters are shown ungrouped.");
                return null;
            }
        }

        // The characters are optional: without them the AI plays with the parameter defaults.
        private static Populous.Data.AI.AiCharacterCatalog ReadAiCharacters()
        {
            try
            {
                return BakedContentReader.ReadAiCharacters();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[LevelViewer] no usable AI characters (" + e.Message + "): the AI plays without one.");
                return null;
            }
        }

        // Difficulty or characters naming a parameter the catalog lacks (a mod) are dropped, not the whole AI. Every computer
        // tribe draws a skirmish character (levels will name theirs).
        private static Populous.AI.AiSetup NewAiSetup(Populous.Data.AI.AiParameterCatalog parameters)
        {
            Populous.Data.AI.AiOpeningCatalog openings = ReadAiOpenings();
            Populous.Data.AI.AiSkillCatalog skills = ReadAiDifficulty();
            Populous.Data.AI.AiCharacterCatalog characters = ReadAiCharacters();
            try
            {
                new Populous.AI.AiSetup(parameters, null, null, characters);
            }
            catch (System.Collections.Generic.KeyNotFoundException e)
            {
                Debug.LogWarning("[LevelViewer] AI characters ignored (" + e.Message + ").");
                characters = null;
            }

            try
            {
                new Populous.AI.AiSetup(parameters, null, skills);
            }
            catch (System.Collections.Generic.KeyNotFoundException e)
            {
                Debug.LogWarning("[LevelViewer] AI difficulty ignored (" + e.Message + "): every skill plays like normal.");
                skills = null;
            }

            return new Populous.AI.AiSetup(parameters, openings, skills, characters).DrawCharacters();
        }

        private void LoadAi()
        {
            try
            {
                _aiSetup = NewAiSetup(BakedContentReader.ReadAiParameters()).AddStandardModules(strategist: true).Validate();
            }
            catch (System.IO.IOException e)
            {
                Debug.LogWarning("[LevelViewer] no baked AI parameters (" + e.Message + "): computer tribes stay idle. Run Populous > Bake content.");
            }
            catch (ContentFormatException e)
            {
                Debug.LogWarning("[LevelViewer] malformed baked AI parameters (" + e.Message + "): computer tribes stay idle.");
            }
            catch (KeyNotFoundException e)
            {
                Debug.LogWarning("[LevelViewer] stale baked AI parameters (" + e.Message + "): computer tribes stay idle. Run Populous > Bake content.");
            }
        }
    }
}
