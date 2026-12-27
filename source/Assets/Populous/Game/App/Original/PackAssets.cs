using System;
using System.Collections.Generic;
using Populous.App.Intro;
using Populous.Assets;
using Populous.Audio.Clips;
using Populous.Conversion.Pack;
using Populous.Conversion.Video;
using Populous.Presentation.Appearance;
using Populous.Presentation.Selection;
using Populous.Presentation.Worlds;
using Populous.UI.Text;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>
    /// The assets of the player's pack. Each family's file is read when something of it is first asked for; what was made of it
    /// is kept until <see cref="Dispose"/>, for every match.
    /// </summary>
    public sealed class PackAssets : IGameAssets, IDisposable
    {
        private readonly PackReader _pack;
        private readonly PackTextures _interface;
        private readonly PackTextures _effects;
        private readonly PackSprites _sprites;
        private readonly Lazy<PackAppearanceAssets> _appearance;
        private readonly Lazy<PackAudioClips> _clips;
        private readonly Lazy<PackWorlds> _worlds;
        private readonly Lazy<PackContent> _content;
        private readonly Lazy<PackFamilyReader> _texts;
        private readonly PackFonts _fonts;
        private readonly Dictionary<string, PackTheme> _themes = new Dictionary<string, PackTheme>(StringComparer.Ordinal);
        private SelectionStyle _selection;

        /// <summary>The assets of <paramref name="pack"/>.</summary>
        public PackAssets(PackReader pack)
        {
            if (pack == null)
            {
                throw new ArgumentNullException(nameof(pack));
            }

            _pack = pack;
            _interface = new PackTextures(() => pack.Read(PackFamilies.Interface));
            _effects = new PackTextures(() => pack.Read(PackFamilies.Effects));
            _sprites = new PackSprites(_interface, _effects);
            _appearance = new Lazy<PackAppearanceAssets>(() => new PackAppearanceAssets(
                new PackTextures(() => pack.Read(PackFamilies.People)), new PackTextures(() => pack.Read(PackFamilies.Models))));
            _clips = new Lazy<PackAudioClips>(() => new PackAudioClips(pack.Read(PackFamilies.Audio), index => ReadOrNull(pack, PackFamilies.Drone(index))));
            _worlds = new Lazy<PackWorlds>(() => new PackWorlds(pack.Read(PackFamilies.Worlds)));
            var shipped = new BuiltInContent();
            _content = new Lazy<PackContent>(() => new PackContent(pack.Read(PackFamilies.Levels), shipped));
            _texts = new Lazy<PackFamilyReader>(() => pack.Read(PackFamilies.Texts));
            _fonts = new PackFonts(() => pack.Read(PackFamilies.Fonts));
        }

        /// <inheritdoc/>
        public IGameSprites Sprites => _sprites;

        /// <inheritdoc/>
        public IGameFonts Fonts => _fonts;

        /// <inheritdoc/>
        public IGameContent Content => _content.Value;

        /// <inheritdoc/>
        public ITextTables Texts(ITextTables shipped) => new PackTextTables(shipped, _texts.Value);

        /// <inheritdoc/>
        public IAppearanceAssetSource Appearance(BuiltInAppearanceAssets shipped) => _appearance.Value;

        /// <inheritdoc/>
        public IAudioClipSource Clips(BuiltInAudioClips shipped) => _clips.Value;

        /// <inheritdoc/>
        public WorldCatalog Worlds(WorldCatalog shipped) => _worlds.Value.Catalog;

        /// <inheritdoc/>
        public HudTheme Theme(string name)
        {
            if (!_themes.TryGetValue(name, out PackTheme theme))
            {
                HudTheme shipped = Resources.Load<HudTheme>(BuiltInAssets.ThemeResource + name);
                theme = shipped != null ? new PackTheme(shipped, name, _interface) : null;
                _themes[name] = theme;
            }

            return theme?.Theme;
        }

        /// <inheritdoc/>
        public SelectionStyle Selection(SelectionStyle shipped)
        {
            if (_selection == null)
            {
                _selection = PackSelection.Fill(shipped, _interface);
            }

            return _selection;
        }

        /// <inheritdoc/>
        public IReadOnlyList<IIntroVideo> IntroVideos(string language) => new[]
        {
            Video(VideoConverter.Logo, VideoConverter.Logo, VideoConverter.AnyLanguage),
            Video(VideoConverter.Intro + "-" + language, VideoConverter.Intro, language),
        };

        /// <summary>Destroys everything made of the pack.</summary>
        public void Dispose()
        {
            foreach (PackTheme theme in _themes.Values)
            {
                theme?.Dispose();
            }

            _themes.Clear();
            UnityObjects.Destroy(_selection);
            _selection = null;
            if (_appearance.IsValueCreated)
            {
                _appearance.Value.Dispose();
            }

            if (_clips.IsValueCreated)
            {
                _clips.Value.Dispose();
            }

            if (_worlds.IsValueCreated)
            {
                _worlds.Value.Dispose();
            }

            _fonts.Dispose();
            _interface.Dispose();
            _effects.Dispose();
        }

        // Read on another thread, and not kept: some 40 MB.
        private IIntroVideo Video(string name, string video, string language) => new TgqVideoSource(name, () =>
        {
            PackFamilyReader family = ReadOrNull(_pack, PackFamilies.Video(video));
            return family == null ? null : VideoConverter.Open(family, video, language);
        });

        private static PackFamilyReader ReadOrNull(PackReader pack, string id) => pack.Manifest.Find(id) != null ? pack.Read(id) : null;
    }
}
