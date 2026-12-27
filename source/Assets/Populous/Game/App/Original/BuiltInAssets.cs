using System.Collections.Generic;
using Populous.App.Intro;
using Populous.Assets;
using Populous.Audio.Clips;
using Populous.Presentation.Appearance;
using Populous.Presentation.Selection;
using Populous.Presentation.Worlds;
using Populous.UI.Text;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The assets imported into the project. In the editor, a scene that holds no table gets the project's.</summary>
    public sealed class BuiltInAssets : IGameAssets
    {
        /// <summary>Resources path of the themes.</summary>
        public const string ThemeResource = "Ui/Themes/";

        /// <inheritdoc/>
        public IGameSprites Sprites { get; } = new BuiltInSprites();

        /// <inheritdoc/>
        public IGameFonts Fonts { get; } = new BuiltInFonts();

        /// <inheritdoc/>
        public IGameContent Content { get; } = new BuiltInContent();

        /// <inheritdoc/>
        public ITextTables Texts(ITextTables shipped) => shipped;

        /// <inheritdoc/>
        public IAppearanceAssetSource Appearance(BuiltInAppearanceAssets shipped) => OrProject(shipped, Viewer.PeopleViews.BuiltInAssetsPath);

        /// <inheritdoc/>
        public IAudioClipSource Clips(BuiltInAudioClips shipped) => OrProject(shipped, BuiltInAudioClips.AssetPath);

        /// <inheritdoc/>
        public WorldCatalog Worlds(WorldCatalog shipped) => shipped != null ? shipped : WorldCatalogLink.Load();

        /// <inheritdoc/>
        public HudTheme Theme(string name) => Resources.Load<HudTheme>(ThemeResource + name);

        /// <inheritdoc/>
        public SelectionStyle Selection(SelectionStyle shipped) => shipped;

        /// <inheritdoc/>
        public IReadOnlyList<IIntroVideo> IntroVideos(string language)
        {
            var videos = new List<IIntroVideo>();
            foreach (string file in Intro.IntroVideos.Sequence(Application.streamingAssetsPath, language))
            {
                videos.Add(new FileVideo(file));
            }

            return videos;
        }

        // A missing asset must be a real null: the callers see it through an interface, where Unity's == does not work.
        private static T OrProject<T>(T shipped, string path)
            where T : ScriptableObject
        {
#if UNITY_EDITOR
            if (shipped == null)
            {
                shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            }
#endif
            return shipped != null ? shipped : null;
        }
    }
}
