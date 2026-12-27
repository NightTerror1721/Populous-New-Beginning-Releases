using Populous.Assets;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine.TextCore;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// What menus are drawn with (plan F13.9a): the HUD atlas (menu boxes, sliders, the message slab, button frames), the
    /// original front-end font (D18) with one material per role, and the texts.
    /// </summary>
    public sealed class MenuLook
    {
        /// <summary>Item text size, virtual px (the 33 px font's 28 px glyphs read as 20 at 480).</summary>
        public const float ItemSize = 20f;

        /// <summary>Title size, virtual px.</summary>
        public const float TitleSize = 26f;

        /// <summary>Small text size (values, rows, message texts), virtual px.</summary>
        public const float SmallSize = 14f;

        /// <summary>Message slab text size, virtual px (the HUD's 12 px font).</summary>
        public const float InkSize = 12f;

        private readonly Material[] _roles = new Material[6];
        private Material _ink;
        private TMP_FontAsset _tooltipFont;
        private Texture2D _inkRamp;
        private uint[] _inkColours;
        private uint _inkShadow;
        private int _inkOffset = -1;

        /// <summary>A look with <paramref name="atlas"/>, <paramref name="text"/> and <paramref name="sprites"/>; <paramref name="fonts"/> null = the project's.</summary>
        public MenuLook(HudAtlas atlas, ITextSource text, IGameSprites sprites, IGameFonts fonts = null)
        {
            Atlas = atlas;
            Text = text;
            Sprites = sprites ?? throw new System.ArgumentNullException(nameof(sprites));
            UseFonts(fonts ?? new BuiltInFonts());
        }

        /// <summary>Draws with <paramref name="fonts"/> from now on; the labels already styled keep theirs until styled again.</summary>
        public void UseFonts(IGameFonts fonts)
        {
            if (fonts == null)
            {
                throw new System.ArgumentNullException(nameof(fonts));
            }

            DropFonts();
            Font = fonts.Font("FrontEnd-we");
            // Copies: the front-end light moves their shadows every frame (D19) and must not touch the assets.
            _roles[(int)MenuTextRole.Plain] = Copy(fonts.Role("FrontEnd-ft"));
            _roles[(int)MenuTextRole.Disabled] = Copy(fonts.Role("FrontEnd-ft"));
            _roles[(int)MenuTextRole.Normal] = Lighten(Copy(fonts.Role("FrontEnd-lo")));
            _roles[(int)MenuTextRole.Highlight] = Copy(fonts.Role("FrontEnd-hi"));
            _roles[(int)MenuTextRole.Title] = Copy(fonts.Role("FrontEnd-ti"));
            _tooltipFont = fonts.Font("Tooltip-we");
            InkFont = Font != null ? Font : _tooltipFont;
        }

        /// <summary>The atlas as inline sprites of the menus' rich texts (F13.11.6; mouse glyphs as fallback).</summary>
        public Populous.UI.Hud.Rendering.HudIconSprites Icons { get; } = new Populous.UI.Hud.Rendering.HudIconSprites();

        /// <summary>The role materials (shadow offsets are set on them).</summary>
        public Material[] RoleMaterials => _roles;

        /// <summary>Destroys the material copies.</summary>
        public void Dispose()
        {
            DropFonts();
            Icons.Dispose();
        }

        private void DropFonts()
        {
            for (int i = 0; i < _roles.Length; i++)
            {
                ScreenView.Drop(_roles[i]);
                _roles[i] = null;
            }

            ScreenView.Drop(_ink);
            ScreenView.Drop(_inkRamp);
            _ink = null;
            _inkRamp = null;
            _inkColours = null;
        }

        private static Material Copy(Material m)
        {
            if (m == null)
            {
                return null;
            }

            var copy = new Material(m) { name = m.name + " (menu)" };
            copy.EnableKeyword(ShaderUtilities.Keyword_Ratios); // the shadow offset is ours, not rescaled per build
            return copy;
        }

        // The items' ramp is a dark gold that hardly shows on the gold backdrop: lit up, its hue kept (0.1.7). Flat roles have no ramp.
        private static Material Lighten(Material m)
        {
            if (m != null && m.GetTexture(ShaderUtilities.ID_FaceTex) != null)
            {
                m.SetColor(ShaderUtilities.ID_FaceColor, new Color(ItemLight, ItemLight, ItemLight, 1f));
            }

            return m;
        }

        /// <summary>How much the items' colours are lit up.</summary>
        public const float ItemLight = 1.5f;

        /// <summary>Underlay softness of the shadows (SDF units).</summary>
        public const float ShadowSoftness = 0.25f;

        /// <summary>Shadow darkness.</summary>
        public const float ShadowAlpha = 0.55f;

        /// <summary>
        /// The menu texts' shadow: <paramref name="offset"/> virtual px (x right, y down) at <see cref="ItemSize"/>, as far as
        /// the font's SDF padding holds (<see cref="MenuText"/>); off when <paramref name="on"/> is false.
        /// </summary>
        public void SetShadow(Vector2 offset, bool on)
        {
            foreach (Material m in _roles)
            {
                Shadow(m, offset, on);
            }
        }

        private void Shadow(Material m, Vector2 offset, bool on)
        {
            if (m == null)
            {
                return;
            }

            if (!on)
            {
                m.DisableKeyword(ShaderUtilities.Keyword_Underlay);
                return;
            }

            float point = Font != null && Font.faceInfo.pointSize > 0 ? Font.faceInfo.pointSize : ItemSize;
            float gs = m.HasProperty(ShaderUtilities.ID_GradientScale) ? Mathf.Max(1f, m.GetFloat(ShaderUtilities.ID_GradientScale)) : 1f;
            float unit = gs * ItemSize / point; // px per underlay unit at the item size
            float max = Mathf.Max(0f, ((gs - 1f) / gs) - ShadowSoftness);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay); // its build variant is kept by Resources/Ui/Fonts/Variants (shader_feature)
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, ShadowAlpha));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, Mathf.Clamp(offset.x / unit, -max, max));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, Mathf.Clamp(-offset.y / unit, -max, max));
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, ShadowSoftness);
        }

        /// <summary>
        /// The inked texts' look (message box and its framed buttons; F13.11 §3.5): <paramref name="ramp"/> bands top → bottom
        /// of the capitals (baseline … cap line; the line's ascender and descender keep the end colours) as the face texture,
        /// point filtered so the bands stay hard, and a hard <paramref name="shadow"/> <paramref name="offset"/> virtual px
        /// down-right (0 none). Inked labels are always <see cref="InkSize"/>, which the shadow offset is computed for. Rebuilt
        /// only when a value changes.
        /// </summary>
        /// <param name="glyphs">The menus' font (<c>FrontEnd-we</c>) or the tooltip one (<c>Tooltip-we</c>).</param>
        public void SetInk(uint[] ramp, uint shadow, int offset, Populous.Data.Ui.InkFont glyphs = Populous.Data.Ui.InkFont.Menu)
        {
            TMP_FontAsset font = glyphs == Populous.Data.Ui.InkFont.Tooltip && _tooltipFont != null ? _tooltipFont : Font != null ? Font : _tooltipFont;
            if (font == null || ramp == null || ramp.Length == 0)
            {
                return;
            }

            if (font != InkFont)
            {
                ScreenView.Drop(_ink); // another font: its own material and metrics
                _ink = null;
                InkFont = font;
            }

            if (_ink != null && offset == _inkOffset && shadow == _inkShadow && Same(ramp, _inkColours))
            {
                return;
            }

            if (_ink == null)
            {
                _ink = new Material(InkFont.material) { name = InkFont.name + " Ink" };
                _ink.EnableKeyword(ShaderUtilities.Keyword_Ratios);
            }

            // verticalMapping Line spans descender … ascender: one texel per font unit, bands over the cap height only.
            FaceInfo face = InkFont.faceInfo;
            float ascent = face.ascentLine > face.descentLine ? face.ascentLine : face.pointSize;
            float descent = face.ascentLine > face.descentLine ? face.descentLine : 0f;
            float cap = face.capLine > 0f ? face.capLine : ascent;
            int rows = Mathf.Clamp(Mathf.CeilToInt(ascent - descent), ramp.Length, 256);
            if (_inkRamp == null || _inkRamp.height != rows)
            {
                ScreenView.Drop(_inkRamp);
                _inkRamp = new Texture2D(1, rows, TextureFormat.RGBA32, false)
                {
                    name = "Ink Ramp",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,
                };
            }

            var colours = new Color32[rows];
            for (int r = 0; r < rows; r++)
            {
                // Texture rows bottom-up (v = 1 at the line's top); y in font units from the baseline.
                float y = descent + ((r + 0.5f) * (ascent - descent) / rows);
                int band = Mathf.Clamp(Mathf.FloorToInt((cap - y) / cap * ramp.Length), 0, ramp.Length - 1);
                colours[r] = Rgb(ramp[band]);
            }

            _inkRamp.SetPixels32(colours);
            _inkRamp.Apply(false);
            _ink.SetTexture(ShaderUtilities.ID_FaceTex, _inkRamp);
            _ink.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            if (offset > 0)
            {
                float point = InkFont.faceInfo.pointSize > 0 ? InkFont.faceInfo.pointSize : InkSize;
                float gs = _ink.HasProperty(ShaderUtilities.ID_GradientScale) ? Mathf.Max(1f, _ink.GetFloat(ShaderUtilities.ID_GradientScale)) : 1f;
                float unit = gs * InkSize / point; // px per underlay unit at the ink size
                float max = Mathf.Max(0f, (gs - 1f) / gs);
                _ink.EnableKeyword(ShaderUtilities.Keyword_Underlay); // kept in builds by Resources/Ui/Fonts/Variants
                _ink.SetColor(ShaderUtilities.ID_UnderlayColor, Rgb(shadow));
                _ink.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, Mathf.Clamp(offset / unit, -max, max));
                _ink.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, Mathf.Clamp(-offset / unit, -max, max));
                _ink.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f); // a hard pixel shadow, as the 1.5's
            }
            else
            {
                _ink.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            }

            _inkColours = (uint[])ramp.Clone();
            _inkShadow = shadow;
            _inkOffset = offset;
        }

        /// <summary>The inked texts' material (null until <see cref="SetInk"/>: the font's own, white).</summary>
        public Material InkMaterial => _ink;

        private static Color32 Rgb(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private static bool Same(uint[] a, uint[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The sprites.</summary>
        public HudAtlas Atlas
        {
            get => _atlas;
            set
            {
                _atlas = value;
                Icons.Use(value);
            }
        }

        private HudAtlas _atlas;

        /// <summary>The front end's pictures.</summary>
        public IGameSprites Sprites { get; }

        /// <summary>The texts.</summary>
        public ITextSource Text { get; }

        /// <summary>The front-end font (null in tests without Resources).</summary>
        public TMP_FontAsset Font { get; private set; }

        /// <summary>The font of the inked texts (message box), as the box style's <c>inkFont</c> says.</summary>
        public TMP_FontAsset InkFont { get; private set; }

        /// <summary>Material of <paramref name="role"/> (null = the font's default).</summary>
        public Material MaterialOf(MenuTextRole role) => _roles[(int)role];

        /// <summary>The text of key <paramref name="key"/> (<c>orig.N</c> original, else our Ui table); null or empty gives "".</summary>
        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (Text == null)
            {
                return key;
            }

            return Text.Get(KeyOf(key));
        }

        /// <summary>True when <paramref name="key"/> has a text (the source returns the entry name when it has none).</summary>
        public bool Has(string key) => Text != null && !string.IsNullOrEmpty(key) && Text.Get(KeyOf(key)) != KeyOf(key).Entry;

        /// <summary>The explanation's key of <paramref name="key"/> (<c>key.hint</c>), or null when it has none.</summary>
        public string HintOf(string key)
        {
            if (string.IsNullOrEmpty(key) || Text == null)
            {
                return null;
            }

            if (_hintsVersion != Text.Version)
            {
                _hintsVersion = Text.Version;
                _hints.Clear();
            }

            if (!_hints.TryGetValue(key, out string hint))
            {
                hint = key + ".hint";
                hint = Has(hint) ? hint : null;
                _hints[key] = hint;
            }

            return hint;
        }

        private readonly System.Collections.Generic.Dictionary<string, string> _hints =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal);

        private int _hintsVersion = -1;

        /// <summary>The text key of <paramref name="key"/>.</summary>
        public static TextKey KeyOf(string key) =>
            key.StartsWith("orig.", System.StringComparison.Ordinal) ? new TextKey(TextKey.OriginalTable, key) : TextKey.Ui(key);

        /// <summary>The logo's language suffix (<c>felgsp</c> files: en fr sp ja ch tc) for <paramref name="text"/>'s language.</summary>
        public static string LogoLanguage(ITextSource text)
        {
            string lang = text?.Language ?? "en";
            if (lang.StartsWith("es", System.StringComparison.Ordinal))
            {
                return "sp";
            }

            if (lang.StartsWith("fr", System.StringComparison.Ordinal) || lang.StartsWith("ja", System.StringComparison.Ordinal))
            {
                return lang.Substring(0, 2);
            }

            if (lang.StartsWith("zh", System.StringComparison.Ordinal))
            {
                return lang.IndexOf("Hant", System.StringComparison.Ordinal) >= 0 || lang.EndsWith("TW", System.StringComparison.Ordinal) ? "tc" : "ch";
            }

            return "en";
        }

        /// <summary>
        /// True while a dark-panelled screen (a columns screen) styles its texts: <see cref="MenuTextRole.Normal"/> becomes the
        /// ink, as <see cref="MenuTextRole.Plain"/> does everywhere. Set and reset by the screen around its own styling.
        /// </summary>
        public bool Dark { get; set; }

        /// <summary>Styles <paramref name="label"/> for <paramref name="role"/> at <paramref name="size"/>.</summary>
        public void Style(TextMeshProUGUI label, MenuTextRole role, float size)
        {
            if ((role == MenuTextRole.Plain && _ink != null) || (Dark && (role == MenuTextRole.Normal || role == MenuTextRole.Disabled)))
            {
                role = MenuTextRole.Ink; // the front end's dark ramps do not read in small texts nor on a dark panel: the ink's gold does
            }

            bool ink = role == MenuTextRole.Ink;
            TMP_FontAsset font = ink && InkFont != null ? InkFont : Font;
            if (font != null && label.font != font)
            {
                label.font = font;
            }

            Material m = ink ? _ink : MaterialOf(role);
            if (m != null && label.fontSharedMaterial != m)
            {
                label.fontSharedMaterial = m;
            }
            else if (m == null && font != null && label.fontSharedMaterial != font.material)
            {
                label.fontSharedMaterial = font.material;
            }

            if (Icons.Asset != null && label.spriteAsset != Icons.Asset)
            {
                label.spriteAsset = Icons.Asset; // <sprite name=…> of rich texts: atlas icons, mouse glyphs
            }

            label.fontSize = size;
            label.color = Color.white; // inked texts: the ramp is the face texture (1.5 capture, F13.11 §3.5), the vertex colour stays white
            label.verticalMapping = TextureMappingOptions.Line; // the role ramps run top to bottom of each line (D18)
        }
    }
}
