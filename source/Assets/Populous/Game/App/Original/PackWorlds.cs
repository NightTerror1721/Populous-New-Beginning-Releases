using System;
using System.Collections.Generic;
using Populous.Conversion.Pack;
using Populous.Presentation.Worlds;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The worlds of a pack as a catalog. A world's pictures and tables are made when something of it is first asked for.</summary>
    internal sealed class PackWorlds : IDisposable
    {
        private const string Folder = "Content/Worlds/";
        private const string PaletteFile = "/palette.png";

        private readonly PackFamilyReader _family;
        private readonly PackTextures _textures;
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        public PackWorlds(PackFamilyReader family)
        {
            _family = family;
            _textures = new PackTextures(() => family);
            var worlds = new List<WorldAsset>();
            foreach (string key in family.Keys)
            {
                if (key.StartsWith(Folder, StringComparison.Ordinal) && key.EndsWith(PaletteFile, StringComparison.Ordinal))
                {
                    worlds.Add(World(key.Substring(Folder.Length, key.Length - Folder.Length - PaletteFile.Length)));
                }
            }

            Catalog = Keep(ScriptableObject.CreateInstance<WorldCatalog>());
            Catalog.SetWorlds(worlds.ToArray());
        }

        /// <summary>The catalog.</summary>
        public WorldCatalog Catalog { get; }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (UnityEngine.Object made in _made)
            {
                UnityObjects.Destroy(made);
            }

            _made.Clear();
            _textures.Dispose();
        }

        private WorldAsset World(string id)
        {
            WorldAsset world = Keep(ScriptableObject.CreateInstance<WorldAsset>());
            world.name = id;
            world.SetIdentity(id, WorldAsset.DisplayKeyOf(id), WorldOrigin.Original, string.Empty, null);
            world.LoadGraphicsWith(Fill);
            return world;
        }

        private void Fill(WorldAsset world)
        {
            string folder = Folder + world.Id + "/";
            world.SetGraphics(_textures.Get(folder + "palette.png", true), _textures.Get(folder + "sky.png"), Table(folder + "heightColours"),
                Table(folder + "slopeColours"), Table(folder + "noise"), Table(folder + "waterNoise"));
            world.SetLightTable(Table(folder + "fade"));
            world.SetSkyLayers(Layer(folder + "skyBackground", TextureWrapMode.Clamp), Layer(folder + "skyClouds1", TextureWrapMode.Repeat),
                Layer(folder + "skyClouds2", TextureWrapMode.Repeat));
        }

        private TextAsset Table(string key)
        {
            string file = key + ".bytes";
            return _family.Contains(file, PackEntryKind.Data) ? Keep(new TextAsset(new ReadOnlySpan<byte>(_family.Data(file)))) : null;
        }

        // The hardware sky's layers are PNG files of the copy, kept as they are.
        private Texture2D Layer(string key, TextureWrapMode wrap)
        {
            string file = key + ".png";
            if (!_family.Contains(file, PackEntryKind.Data))
            {
                return null;
            }

            Texture2D texture = Keep(new Texture2D(2, 2, TextureFormat.RGBA32, false, false));
            texture.name = PackTextures.NameOf(file);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = wrap;
            byte[] png = _family.Data(file);
            if (!texture.LoadImage(png, false))
            {
                Debug.LogWarning("[Assets] " + file + " of the pack is not a picture.");
                return null;
            }

            byte[] curve = PngGamma.CurveOf(png);
            if (curve != null)
            {
                Color32[] pixels = texture.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    pixels[i] = new Color32(curve[c.r], curve[c.g], curve[c.b], c.a);
                }

                texture.SetPixels32(pixels);
            }

            texture.Apply(false, true);
            return texture;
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
