using System.Collections.Generic;
using Populous.App.Intro;
using Populous.Assets;
using Populous.Audio.Clips;
using Populous.Presentation.Appearance;
using Populous.Presentation.Selection;
using Populous.Presentation.Worlds;
using Populous.UI.Text;
using Populous.UI.Theme;

namespace Populous.App.Original
{
    /// <summary>
    /// Where everything made from the original comes from (plan F18.5.3): the project's own assets or the player's pack. The
    /// parameters are what the scene holds; a source uses it whole, only its numbers, or not at all.
    /// </summary>
    public interface IGameAssets
    {
        /// <summary>The pictures of the interface and the effects.</summary>
        IGameSprites Sprites { get; }

        /// <summary>The fonts of the menus.</summary>
        IGameFonts Fonts { get; }

        /// <summary>The maps and the definitions.</summary>
        IGameContent Content { get; }

        /// <summary>The string tables: <paramref name="shipped"/>, with the original's from this source.</summary>
        ITextTables Texts(ITextTables shipped);

        /// <summary>The sheets, meshes and atlases of people and models, or null when there are none.</summary>
        IAppearanceAssetSource Appearance(BuiltInAppearanceAssets shipped);

        /// <summary>The sounds, or null when there are none.</summary>
        IAudioClipSource Clips(BuiltInAudioClips shipped);

        /// <summary>The worlds, or null when there are none.</summary>
        WorldCatalog Worlds(WorldCatalog shipped);

        /// <summary>The HUD theme called <paramref name="name"/> (Classic, Modern), or null.</summary>
        HudTheme Theme(string name);

        /// <summary>The look of the selection and the pointer, or null for the defaults.</summary>
        SelectionStyle Selection(SelectionStyle shipped);

        /// <summary>The videos of the start, in order, spoken in <paramref name="language"/> (an ISO code) when it can be.</summary>
        IReadOnlyList<IIntroVideo> IntroVideos(string language);
    }
}
