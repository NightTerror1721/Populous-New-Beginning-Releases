using System;
using System.Collections.Generic;
using Populous.App.Content;
using Populous.Audio.Clips;
using Populous.Data.Audio;
using Populous.Data.Content;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// The audio content of a match (plan F14.2): <c>Audio/sounds</c> built into a <see cref="SoundCatalog"/> against the
    /// clip table, and <c>Audio/audio</c>. Missing or broken content logs one warning and leaves the match silent;
    /// <see cref="MatchAudio"/> plays them (F14.3).
    /// </summary>
    public sealed class MatchAudioContent
    {
        private MatchAudioContent(SoundCatalog sounds, AudioRules rules, IAudioClipSource clips, SoundRouteSet routes)
        {
            Sounds = sounds;
            Rules = rules;
            Clips = clips;
            Routes = routes;
        }

        /// <summary>The event → sound rules (empty when <c>routes.json</c> is missing or invalid: only cue sounds play).</summary>
        public SoundRouteSet Routes { get; }

        /// <summary>The clip table the sounds were checked against (null = none: nothing can play).</summary>
        public IAudioClipSource Clips { get; }

        /// <summary>The sounds (null when <c>sounds.json</c> is missing or invalid).</summary>
        public SoundCatalog Sounds { get; }

        /// <summary>The audio rules (the original's values when <c>audio.json</c> is missing).</summary>
        public AudioRules Rules { get; }

        /// <summary>Loads the content; <paramref name="clips"/> null skips the clip check (no clip table yet).</summary>
        public static MatchAudioContent Load(IAudioClipSource clips, string folder = null)
        {
            AudioRules rules;
            try
            {
                rules = BakedContentReader.ReadAudioRules(folder);
            }
            catch (Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[Audio] audio.json: " + e.Message + " (the original's numbers)");
                rules = new AudioRules();
            }

            SoundCatalog sounds = null;
            try
            {
                SoundSet set = BakedContentReader.ReadSounds(folder);
                Func<string, bool> exists = clips != null ? clips.Contains : (Func<string, bool>)null;
                sounds = SoundCatalog.Build(new List<SoundSet> { set }, exists);
                Debug.Log("[Audio] " + sounds.Count + " sounds" + (clips == null ? " (clips not checked: no clip table)" : string.Empty) + ".");
            }
            catch (Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[Audio] sounds.json: " + e.Message + " (no sounds): run Populous > Import original content > Import audio.");
            }

            SoundRouteSet routes;
            try
            {
                routes = BakedContentReader.ReadSoundRoutes(folder);
            }
            catch (Exception e) when (e is System.IO.IOException || e is ContentFormatException)
            {
                Debug.LogWarning("[Audio] routes.json: " + e.Message + " (no voices or event sounds)");
                routes = new SoundRouteSet(Array.Empty<SoundRoute>());
            }

            return new MatchAudioContent(sounds, rules, clips, routes);
        }
    }
}
