using System;
using System.Collections.Generic;
using Populous.Conversion.FrontEnd;
using Populous.Conversion.Pack;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The fonts of a pack. A family is made whole the first time something of it is asked for.</summary>
    internal sealed class PackFonts : IGameFonts, IDisposable
    {
        private readonly Lazy<PackFamilyReader> _family;
        private readonly HashSet<string> _tried = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, TMP_FontAsset> _fonts = new Dictionary<string, TMP_FontAsset>(StringComparer.Ordinal);
        private readonly Dictionary<string, Material> _roles = new Dictionary<string, Material>(StringComparer.Ordinal);
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        /// <summary>The fonts of the family <paramref name="read"/> opens.</summary>
        public PackFonts(Func<PackFamilyReader> read) => _family = new Lazy<PackFamilyReader>(read);

        /// <inheritdoc/>
        public TMP_FontAsset Font(string name)
        {
            Make(name);
            return _fonts.TryGetValue(name, out TMP_FontAsset font) ? font : null;
        }

        /// <inheritdoc/>
        public Material Role(string name)
        {
            Make(name);
            return _roles.TryGetValue(name, out Material role) ? role : null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (UnityEngine.Object made in _made)
            {
                UnityObjects.Destroy(made);
            }

            _made.Clear();
            _fonts.Clear();
            _roles.Clear();
            _tried.Clear();
        }

        // "FrontEnd-we" and "FrontEnd-hi" are of the family "FrontEnd".
        private void Make(string name)
        {
            int dash = name.IndexOf('-');
            string family = dash > 0 ? name.Substring(0, dash) : name;
            string key = FrontEndFontSerializer.KeyOf(family);
            if (!_tried.Add(family) || !_family.Value.Contains(key, PackEntryKind.Data))
            {
                return;
            }

            FrontEndFont converted = FrontEndFontSerializer.FromBytes(_family.Value.Data(key));
            var fonts = new List<TMP_FontAsset>();
            foreach (GlyphSheet sheet in converted.Sheets)
            {
                Texture2D atlas = Keep(FontBuilder.Atlas(sheet));
                TMP_FontAsset font = Keep(ScriptableObject.CreateInstance<TMP_FontAsset>());
                FontBuilder.Fill(font, sheet, atlas, Keep(FontBuilder.PlainMaterial(sheet, atlas)));
                fonts.Add(font);
                _fonts[sheet.Name] = font;
            }

            fonts[0].fallbackFontAssetTable = fonts.GetRange(1, fonts.Count - 1);
            foreach (ColourRamp role in converted.Roles)
            {
                Material material = Keep(new Material(fonts[0].material) { name = role.Name });
                FontBuilder.Paint(material, role, Keep(FontBuilder.Ramp(role)));
                _roles[role.Name] = material;
            }
        }

        private T Keep<T>(T made)
            where T : UnityEngine.Object
        {
            made.hideFlags = HideFlags.DontSave;
            _made.Add(made);
            return made;
        }
    }
}
