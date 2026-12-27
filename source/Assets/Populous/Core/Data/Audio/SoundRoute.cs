using System;
using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>
    /// One rule of <c>Content/Audio/routes.json</c> (plan F14.5): a simulation event, or a per-turn rule with no event, that plays
    /// sounds. <see cref="Rule"/> names the C# rule (<c>play</c> = <see cref="Sound"/> at the event's entity); its sound names
    /// and numbers are data.
    /// </summary>
    public sealed class SoundRoute
    {
        /// <summary>The rule that plays the plain <see cref="Sound"/>.</summary>
        public const string PlayRule = "play";

        /// <summary>Event name ("building.completed"; <c>SimEventKinds.NameOf</c>), or null for a per-turn rule.</summary>
        public string Event;

        /// <summary>The rule (<see cref="PlayRule"/> by default).</summary>
        public string Rule = PlayRule;

        /// <summary>The sound of <see cref="PlayRule"/>.</summary>
        public string Sound;

        /// <summary>The event field holding the entity the sound follows: "a" … "d", or "none" (fixed).</summary>
        public string At = "a";

        /// <summary>Only for these building ids (the <see cref="At"/> entity's definition), or null.</summary>
        public IReadOnlyList<string> Buildings;

        /// <summary>Only for the local viewer's tribe (event field A): voices of the player's own commands.</summary>
        public bool ViewerOnly;

        /// <summary>A rule's sounds by its own keys ("spy2", a spell id …).</summary>
        public IReadOnlyDictionary<string, string> Sounds = Empty;

        /// <summary>A rule's numbers by its own keys.</summary>
        public IReadOnlyDictionary<string, int> Numbers = EmptyNumbers;

        private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly IReadOnlyDictionary<string, int> EmptyNumbers = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>The sound of <paramref name="key"/>, or null.</summary>
        public string SoundOf(string key) => key != null && Sounds.TryGetValue(key, out string name) ? name : null;

        /// <summary>The number of <paramref name="key"/>, or <paramref name="fallback"/>.</summary>
        public int NumberOf(string key, int fallback) => Numbers.TryGetValue(key, out int value) ? value : fallback;
    }
}
