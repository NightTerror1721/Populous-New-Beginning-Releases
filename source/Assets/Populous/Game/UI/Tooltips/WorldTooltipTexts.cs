using System.Collections.Generic;
using Populous.Assets;
using UnityEngine;

namespace Populous.UI.Tooltips
{
    /// <summary>
    /// The tooltips of own people and buildings and of the F9.16 bars (<c>Resources/Ui/Text/tooltips-&lt;language&gt;</c>: a key,
    /// a tab, the text in our format, as the importer writes them).
    /// </summary>
    public sealed class WorldTooltipTexts
    {
        private readonly Dictionary<string, string> _texts = new Dictionary<string, string>(System.StringComparer.Ordinal);

        /// <summary>The texts of <paramref name="sprites"/> in <paramref name="language"/> (English when it has none).</summary>
        public WorldTooltipTexts(string language, IGameSprites sprites)
        {
            string lines = sprites.Text("Ui/Text/tooltips-" + language) ?? sprites.Text("Ui/Text/tooltips-en");
            if (lines != null)
            {
                Parse(lines);
            }
        }

        /// <summary>Texts made from <paramref name="lines"/> (tests).</summary>
        public static WorldTooltipTexts FromText(string lines)
        {
            var texts = new WorldTooltipTexts();
            texts.Parse(lines);
            return texts;
        }

        private WorldTooltipTexts()
        {
        }

        /// <summary>The language of the player's system: Spanish or English.</summary>
        public static string SystemLanguage => Application.systemLanguage == UnityEngine.SystemLanguage.Spanish ? "es" : "en";

        /// <summary>Texts loaded.</summary>
        public int Count => _texts.Count;

        /// <summary>The text of <paramref name="key"/>, or null.</summary>
        public string Get(string key) => key != null && _texts.TryGetValue(key, out string text) ? text : null;

        private void Parse(string lines)
        {
            foreach (string line in lines.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0)
                {
                    _texts[line.Substring(0, tab)] = line.Substring(tab + 1).TrimEnd('\r');
                }
            }
        }
    }
}
