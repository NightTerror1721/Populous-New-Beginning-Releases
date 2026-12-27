using TMPro;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>
    /// A look of the HUD (plan F13 D7, Q2): its sprites, the scale rule and filter, the Evo styler preset, the font and
    /// whether soft effects (shadows, glows, smooth scrolling) are on. Classic = the 1.5's look (integer scale, point filter);
    /// Modern = the same sprites and ochre colours, upscaled and smooth, with soft shadows. Data, not code: a mod adds a theme.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/UI/HUD theme", fileName = "HudTheme")]
    public sealed class HudTheme : ScriptableObject
    {
        [SerializeField, Tooltip("Stable id (saved in the settings).")]
        private string _id = "classic";

        [SerializeField]
        private HudScaleRule _scale = HudScaleRule.Integer;

        [SerializeField]
        private FilterMode _filter = FilterMode.Point;

        [SerializeField]
        private HudSpriteSet _sprites;

        [SerializeField, Tooltip("Evo UI styler preset for menus and widgets (optional).")]
        private Evo.UI.StylerPreset _styler;

        [SerializeField]
        private TMP_FontAsset _font;

        [SerializeField, Tooltip("Soft shadows, glows and smooth animations.")]
        private bool _effects;

        /// <summary>Stable id.</summary>
        public string Id => _id;

        /// <summary>Scale rule.</summary>
        public HudScaleRule Scale => _scale;

        /// <summary>Filter of sprites and baked surfaces.</summary>
        public FilterMode Filter => _filter;

        /// <summary>The sprites.</summary>
        public HudSpriteSet Sprites => _sprites;

        /// <summary>The Evo styler preset (may be null).</summary>
        public Evo.UI.StylerPreset Styler => _styler;

        /// <summary>The HUD's font (may be null until F13.2 imports the original fonts).</summary>
        public TMP_FontAsset Font => _font;

        /// <summary>Soft effects on.</summary>
        public bool Effects => _effects;

        /// <summary>A theme built in code (tests, fallback when no asset is assigned).</summary>
        public static HudTheme Create(string id, HudScaleRule scale, FilterMode filter, HudSpriteSet sprites, bool effects)
        {
            HudTheme theme = CreateInstance<HudTheme>();
            theme._id = id;
            theme._scale = scale;
            theme._filter = filter;
            theme._sprites = sprites;
            theme._effects = effects;
            theme.name = id;
            return theme;
        }

        /// <summary>Assigns the sprites (the importer fills the themes it finds).</summary>
        public void SetSprites(HudSpriteSet sprites) => _sprites = sprites;
    }
}
