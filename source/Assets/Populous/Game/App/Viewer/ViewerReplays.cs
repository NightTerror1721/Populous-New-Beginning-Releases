using System.Collections.Generic;
using System.IO;
using Populous.App.Content;
using Populous.App.Replays;
using Populous.Data.Content;
using Populous.Data.Levels;
using Populous.Data.Replays;
using Populous.Simulation.Matches;
using Populous.Simulation.Replays;
using Populous.Simulation.Session;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's replays (plan F4.7): Record restarts the level on a new seed so the replay starts at tick 0, Stop saves
    /// it, Play last runs the newest file on a match built from its header and shows its verification. IMGUI: a dev tool.
    /// </summary>
    internal sealed class ViewerReplays
    {
        /// <summary>The replay of a league game folder (Tools/AiLeague <c>league.py view</c>).</summary>
        public const string LeagueReplayFile = "replay.bjson";

        /// <summary>The incidents of a league game folder.</summary>
        public const string LeagueIncidentsFile = "incidents.json";

        private readonly IViewerHost _host;
        private ReplayRecorder _recorder;
        private ReplayPlayer _player;
        private string _file = string.Empty;
        private string _line = string.Empty;
        private bool _honourSessionCommands;
        private string _leagueGame = string.Empty;

        /// <summary>Works on <paramref name="host"/>'s match.</summary>
        public ViewerReplays(IViewerHost host)
        {
            _host = host ?? throw new System.ArgumentNullException(nameof(host));
        }

        /// <summary>True while a replay plays: the match takes no commands of the viewer.</summary>
        public bool IsPlaying => _player != null;

        /// <summary>The recording of the match on screen, or null (a save keeps its replay so far, plan F17.3 S.6).</summary>
        public ReplayRecorder Recorder => _recorder != null && _recorder.IsRecording ? _recorder : null;

        /// <summary>Goes on recording a match loaded from a save whose replay was <paramref name="recorded"/>.</summary>
        public void Resume(ReplayDocument recorded)
        {
            Drop();
            _recorder = ReplayRecorder.Resume(_host.Runner.Match, Application.version, recorded);
            _line = "Recording " + recorded.Header.LevelId + " (loaded at tick " + recorded.EndTick + ")";
        }

        /// <summary>Ends the recording (unsaved) or the playback, as the match on screen goes.</summary>
        public void Drop()
        {
            if (_recorder != null && _recorder.IsRecording)
            {
                _recorder.Finish();
            }

            _recorder = null;
            _player = null;
        }

        /// <summary>Replays the recorded pauses and speeds on <paramref name="session"/> when the panel asks for it.</summary>
        public void ApplySessionCommands(MatchSession session)
        {
            if (_player != null && _honourSessionCommands)
            {
                _player.ApplySessionCommands(session);
            }
        }

        /// <summary>The replay rows of the debug panel (inside its GUILayout area).</summary>
        public void DrawControls()
        {
            if (_host.Definitions == null)
            {
                return;
            }

            GUILayout.Label("Replay");
            GUILayout.BeginHorizontal();
            if (_recorder != null)
            {
                if (GUILayout.Button("Stop and save"))
                {
                    StopRecording();
                }
            }
            else
            {
                if (GUILayout.Button("Record"))
                {
                    StartRecording();
                }

                if (GUILayout.Button("Play last"))
                {
                    PlayLast();
                }
            }

            GUILayout.EndHorizontal();
            _honourSessionCommands = GUILayout.Toggle(_honourSessionCommands, "Replay recorded pauses and speeds");
            // F19.7 P16 (development mode): a game folder of the AI league (league.py view), watched with its incidents.
            GUILayout.BeginHorizontal();
            _leagueGame = GUILayout.TextField(_leagueGame, GUILayout.MinWidth(160f));
            if (_recorder == null && GUILayout.Button("Watch league game"))
            {
                WatchLeagueGame(_leagueGame.Trim());
            }

            GUILayout.EndHorizontal();
            if (_player != null)
            {
                ReplayVerification result = _player.Verify();
                _line = "Replay " + _file + ": tick " + _player.Match.View.Tick + " / " + _player.Replay.EndTick + ", " + result.Message;
            }

            if (_line.Length > 0)
            {
                GUILayout.Label(_line);
            }
        }

        private void StartRecording()
        {
            if (_host.Definitions == null || _host.Level == null)
            {
                return;
            }

            if (!_host.RestartForRecording(out bool inlineLevel, out string refusal))
            {
                _line = refusal;
                return;
            }

            bool spectating = _host.Spectating;
            _recorder = new ReplayRecorder(_host.Runner.Match, Application.version, spectating: spectating, inlineLevel: inlineLevel);
            _line = "Recording " + _host.Level.Id + " from tick 0" + (spectating ? " (all AI, watched)" : string.Empty);
        }

        private void StopRecording()
        {
            ReplayDocument replay = _recorder.Finish();
            _recorder = null;
            try
            {
                string path = ReplayFiles.Write(replay);
                _line = "Saved " + Path.GetFileName(path) + ": " + replay.EndTick + " ticks, " + replay.Commands.Count + " commands";
                Debug.Log("[LevelViewer] Replay saved to " + path);
            }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
            {
                _line = "Replay not saved: " + e.Message;
            }
        }

        private void PlayLast()
        {
            IReadOnlyList<string> files = ReplayFiles.List();
            if (files.Count == 0)
            {
                _line = "No replay saved yet (" + ReplayFiles.Folder + ")";
                return;
            }

            Play(files[0]);
        }

        // A league game folder holds replay.bjson and incidents.json (Tools/AiLeague league.py view): the replay is watched
        // under the director and the incidents become its interest (dev group).
        private void WatchLeagueGame(string folder)
        {
            string replay = Path.Combine(folder, LeagueReplayFile);
            if (folder.Length == 0 || !File.Exists(replay))
            {
                _line = "No " + LeagueReplayFile + " in \"" + folder + "\" (run: league.py view GAME_DIR)";
                return;
            }

            if (!Play(replay))
            {
                return;
            }

            string incidents = Path.Combine(folder, LeagueIncidentsFile);
            if (!File.Exists(incidents))
            {
                _file += " [no " + LeagueIncidentsFile + "]"; // the replay line is redrawn every frame
                return;
            }

            try
            {
                Populous.Data.Spectator.LeagueIncidentFile file =
                    Populous.Data.Spectator.LeagueIncidentSerializer.FromJson(File.ReadAllText(incidents), ContentTrust.Untrusted);
                string count = file.Incidents.Count + " incidents";
                if (!_host.ShowIncidents(file))
                {
                    count += " not shown (not an all-AI replay)";
                }

                _file += " [league " + file.Game + ", " + count + "]"; // the replay line is redrawn every frame
            }
            catch (System.Exception e) when (e is IOException || e is ContentFormatException || e is System.UnauthorizedAccessException)
            {
                _line = "Incidents not read: " + e.Message;
            }
        }

        // Refused replays leave the current match alone.
        private bool Play(string path)
        {
            ReplayDocument replay;
            LevelDefinition level;
            try
            {
                replay = ReplayFiles.Read(path);
                level = replay.Header.Level; // a generated map travels inside the replay
                if (level == null)
                {
                    level = replay.Header.Skirmish != null
                        ? Flow.SkirmishMatches.Build(replay.Header.Skirmish, _host.Definitions, replay.Header.Seed).Level
                        : BakedContentReader.ReadLevel(replay.Header.LevelId);
                }
            }
            catch (System.Exception e) when (e is IOException || e is ContentFormatException || e is System.ArgumentException
                || e is KeyNotFoundException)
            {
                _line = "Replay not read: " + e.Message;
                return false;
            }

            Match match = ReplayPlayer.CreateMatch(replay, level, _host.Definitions, _host.Log);
            ReplayVerification created = ReplayPlayer.TryCreate(replay, match, out ReplayPlayer player);
            if (player == null)
            {
                _line = "Replay refused: " + created.Message;
                return false;
            }

            bool baked = replay.Header.Level == null && replay.Header.Skirmish == null;
            _host.Select(baked ? level.Id : null); // a generated or skirmish map is not in the list: "Restart level" has none
            _host.RunReplay(match, level, replay.Header.Spectating);
            // Nothing may change a replay's match: no sim.* console commands while it plays (R / F are off too).
            _host.DropConsoles();
            _host.Runner.Session.StopAtTick = replay.EndTick;
            _player = player;
            _file = Path.GetFileName(path);
            _line = string.Empty; // the replay's own line from the next frame on
            return true;
        }
    }
}
