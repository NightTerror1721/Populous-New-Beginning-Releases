using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Levels;

namespace Populous.Data.Looks
{
    /// <summary>
    /// Resolves the looks of a match (plan F19.4, §3 point 4): each tribe's default (<c>tribes.json</c>; the classic look
    /// when the manifest leaves a tribe out), then the level's override, then the setup's (skirmish, multiplayer), field by
    /// field. Checks that every colour exists and that no two tribes in play share one (Q2; tribes not in play are not
    /// checked, Q6).
    /// </summary>
    public static class TribeLookResolver
    {
        /// <summary>The defaults alone (no level, no setup): what the viewer shows before a match is chosen.</summary>
        /// <exception cref="ContentFormatException">A default names a colour that does not exist.</exception>
        public static MatchTribeLooks Defaults(TribesAppearance defaults, TribeColours colours) => Resolve(defaults, colours, null, null);

        /// <summary>The looks of a match.</summary>
        /// <param name="defaults">The tribes manifest (null: classic looks).</param>
        /// <param name="colours">The colours every look must name.</param>
        /// <param name="level">The level (null: no level overrides and no uniqueness check).</param>
        /// <param name="setupOverrides">The setup's overrides by tribe (null: none).</param>
        /// <exception cref="ContentFormatException">An unknown colour, or two tribes in play with the same colour.</exception>
        /// <exception cref="ArgumentException">A setup override for the neutral tribe.</exception>
        public static MatchTribeLooks Resolve(TribesAppearance defaults, TribeColours colours, LevelDefinition level,
            IReadOnlyDictionary<TribeId, TribeLookOverride> setupOverrides)
        {
            if (colours == null)
            {
                throw new ArgumentNullException(nameof(colours));
            }

            var looks = new TribeLook[TribeId.MaxTribes];
            for (int i = 0; i < looks.Length; i++)
            {
                looks[i] = MatchTribeLooks.Classic.Get(TribeId.FromIndex(i));
            }

            if (defaults != null)
            {
                foreach (TribeAppearanceDefinition tribe in defaults.Tribes)
                {
                    looks[tribe.Tribe.Index] = tribe.DefaultLook;
                }
            }

            if (level != null)
            {
                foreach (LevelTribe tribe in level.Tribes)
                {
                    if (tribe.Look != null)
                    {
                        looks[tribe.Id.Index] = tribe.Look.ApplyTo(looks[tribe.Id.Index]);
                    }
                }
            }

            if (setupOverrides != null)
            {
                foreach (KeyValuePair<TribeId, TribeLookOverride> pair in setupOverrides)
                {
                    if (pair.Key.IsNeutral)
                    {
                        throw new ArgumentException("neutral has no look", nameof(setupOverrides));
                    }

                    if (pair.Value != null)
                    {
                        looks[pair.Key.Index] = pair.Value.ApplyTo(looks[pair.Key.Index]);
                    }
                }
            }

            for (int i = 0; i < looks.Length; i++)
            {
                if (!colours.TryGet(looks[i].ColourId, out _))
                {
                    throw new ContentFormatException("tribe " + (i + 1) + " look.colour", "no colour is called \"" + looks[i].ColourId + "\"");
                }
            }

            if (level != null)
            {
                CheckUniqueColours(level, looks);
            }

            return new MatchTribeLooks(looks);
        }

        private static void CheckUniqueColours(LevelDefinition level, TribeLook[] looks)
        {
            IReadOnlyList<LevelTribe> tribes = level.Tribes;
            for (int a = 0; a < tribes.Count; a++)
            {
                for (int b = a + 1; b < tribes.Count; b++)
                {
                    string colour = looks[tribes[a].Id.Index].ColourId;
                    if (string.Equals(colour, looks[tribes[b].Id.Index].ColourId, StringComparison.Ordinal))
                    {
                        throw new ContentFormatException("tribes", "tribes " + tribes[a].Id.Raw + " and " + tribes[b].Id.Raw
                            + " are both \"" + colour + "\": two tribes in play cannot share a colour");
                    }
                }
            }
        }
    }
}
