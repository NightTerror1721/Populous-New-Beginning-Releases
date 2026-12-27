using System.Globalization;
using System.Text;
using Populous.Audio.Director;
using Populous.Audio.Music;
using Populous.Data.Audio;
using QFSW.QC;

namespace Populous.App.Matches
{
    /// <summary>
    /// Sound in the developer console (plan F14.10): <c>audio.play</c> a sound by id, <c>audio.voices</c> lists the busy voices,
    /// <c>audio.stats</c> the director's counters, <c>audio.music</c> switches the music set or the fight level.
    /// </summary>
    public sealed class AudioConsoleCommands
    {
        private readonly MatchAudio _audio;

        /// <summary>Commands for <paramref name="audio"/>.</summary>
        public AudioConsoleCommands(MatchAudio audio) => _audio = audio;

        /// <summary>Plays a sound by id as a fixed (non-positional) sound.</summary>
        [Command("audio.play", "Plays a sound by id (sounds.json), not positional", MonoTargetType.Registry)]
        public string Play(string id)
        {
            AudioDirector director = _audio.Director;
            if (director == null)
            {
                return "no sound";
            }

            if (!_audio.Catalog.TryGet(id, out SoundId sound))
            {
                return "no sound \"" + id + "\"";
            }

            return director.Play(SoundRequest.FixedSound(sound)) ? "playing" : "refused (voices busy or de-duplicated)";
        }

        /// <summary>The busy voices.</summary>
        [Command("audio.voices", "Lists the busy voices (sound, volume, source)", MonoTargetType.Registry)]
        public string Voices()
        {
            AudioDirector director = _audio.Director;
            if (director == null)
            {
                return "no sound";
            }

            var text = new StringBuilder();
            text.Append(director.ActiveVoices).Append(" / ").Append(director.MaxVoices).Append(" voices");
            System.ReadOnlySpan<Populous.Audio.Voices.VoiceState> voices = director.Voices;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i].Active)
                {
                    text.Append('\n').Append(i.ToString(CultureInfo.InvariantCulture)).Append(": ")
                        .Append(_audio.Catalog.Get(voices[i].Sound).Id);
                }
            }

            return text.ToString();
        }

        /// <summary>The director's counters.</summary>
        [Command("audio.stats", "Sound counters: started, refused, stolen, busy voices", MonoTargetType.Registry)]
        public string Stats()
        {
            AudioDirector d = _audio.Director;
            return d == null
                ? "no sound"
                : "started " + d.Started + ", refused " + d.Refused + ", stolen " + d.Stolen + ", busy " + d.ActiveVoices + " / " + d.MaxVoices;
        }

        /// <summary>Switches the music set (restarts the music) or shows the current one.</summary>
        [Command("audio.music", "Switches the music set (original15, originalTB…) or shows it with no argument", MonoTargetType.Registry)]
        public string Music(string set = null)
        {
            MusicDirector music = _audio.Music;
            if (!string.IsNullOrEmpty(set))
            {
                _audio.SwitchMusic(set);
            }

            IMusicModel model = music.Model;
            return "set " + (music.Set?.Id ?? "none") + (model != null ? ", fight level " + model.Level : ", front end");
        }

        /// <summary>Forces the music's fight level until the next world update.</summary>
        [Command("audio.fight", "Sets the music's fight level 0, 1 or 2 (the next world update sets it again)", MonoTargetType.Registry)]
        public string Fight(int level)
        {
            if (level < 0 || level > 2)
            {
                return "fight level is 0, 1 or 2";
            }

            _audio.Music.SetLevel(level);
            return "fight level " + level;
        }
    }
}
