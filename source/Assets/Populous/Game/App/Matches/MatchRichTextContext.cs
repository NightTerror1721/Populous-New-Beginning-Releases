using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Definitions;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.UI.Messages;
using Populous.UI.Slots.Sources;
using Populous.UI.Text;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// What a match's rich texts look up (plan F13.11.6): named colours from <c>textStyles.json</c>, tribe colours and names,
    /// HUD icons by kind (spell / building / unit / msg / hud) and the keys of an input action.
    /// </summary>
    public sealed class MatchRichTextContext : IRichTextContext
    {
        private readonly TextStyles _styles;
        private readonly ITextSource _text;

        /// <summary>A context with <paramref name="styles"/> (null: no named colours) and texts <paramref name="text"/>.</summary>
        public MatchRichTextContext(TextStyles styles, ITextSource text)
        {
            _styles = styles ?? TextStyles.Empty;
            _text = text;
        }

        /// <summary>The match whose spell icons are named (null: spells by id).</summary>
        public IWorldView World { get; set; }

        /// <summary>The message kinds (for <c>msg:</c> icons).</summary>
        public MessageKinds Kinds { get; set; }

        /// <summary>Tribe colours by index 0 … 7 (the scanner's circle colours); null: the classic ones.</summary>
        public TribeColourSource TribeColours { get; set; }

        /// <summary>The match's tribal names (a level's own, else each tribe's shaman's); classic until a match is shown.</summary>
        public MatchTribalNames TribalNames { get; set; } = MatchTribalNames.Classic;

        /// <summary>The keys of an input action path, null unknown (the rebind service).</summary>
        public Func<string, string> Keys { get; set; }

        /// <inheritdoc/>
        public bool TryColour(string name, out uint rgb) => _styles.TryColour(name, out rgb);

        /// <inheritdoc/>
        public bool TryTribeColour(int tribe, out uint rgb)
        {
            rgb = 0;
            int index = tribe - 1;
            if (index < 0 || index >= Populous.Core.Identity.TribeId.MaxTribes)
            {
                return false;
            }

            Color32 c;
            if (TribeColours == null || !TribeColours(index, out c))
            {
                Color32[] classic = MessagePresenter.DefaultTribeColours;
                if (index >= classic.Length)
                {
                    return false;
                }

                c = classic[index];
            }

            rgb = ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;
            return true;
        }

        /// <inheritdoc/>
        public string TribeName(int tribe) => Name(tribe, TribeNames.Colour(tribe));

        /// <inheritdoc/>
        public string TribalName(int tribe)
        {
            if (!TribeNames.IsPlayable(tribe))
            {
                return null;
            }

            return (TribalNames ?? MatchTribalNames.Classic).Get(tribe, _text) ?? tribe.ToString(CultureInfo.InvariantCulture); // no text: its number
        }

        private string Name(int tribe, TextKey key)
        {
            if (!TribeNames.IsPlayable(tribe))
            {
                return null;
            }

            string name = _text?.Get(key);
            return string.IsNullOrEmpty(name) || name == key.Entry ? tribe.ToString(CultureInfo.InvariantCulture) : name; // no text: its number
        }

        /// <inheritdoc/>
        public string IconSprite(string kind, string id)
        {
            switch (kind)
            {
                case "spell":
                    return "icon-" + SpellIcon(id) + "-available";
                case "building":
                    return BuildingSlotSource.IconName(id, "available");
                case "unit":
                    return "cell-" + id;
                case "msg":
                    int k = Kinds != null ? Kinds.IndexOf(id) : -1;
                    return k >= 0 ? Kinds[k].Sprite : null;
                case "hud":
                    return id;
                default:
                    return null;
            }
        }

        /// <inheritdoc/>
        public string KeyText(string action) => Keys?.Invoke(action);

        // A spell's icon name is its definition's (or its id).
        private string SpellIcon(string id)
        {
            IReadOnlyList<SpellDefinition> spells = World?.Definitions?.Source?.Spells;
            if (spells != null)
            {
                for (int i = 0; i < spells.Count; i++)
                {
                    if (string.Equals(spells[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        return string.IsNullOrEmpty(spells[i].Icon) ? spells[i].Id : spells[i].Icon;
                    }
                }
            }

            return id;
        }
    }
}
