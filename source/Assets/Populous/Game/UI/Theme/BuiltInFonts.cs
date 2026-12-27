using TMPro;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>The fonts imported into the project, under <c>Resources/Ui/Fonts</c>.</summary>
    public sealed class BuiltInFonts : IGameFonts
    {
        private const string Folder = "Ui/Fonts/";

        /// <inheritdoc/>
        public TMP_FontAsset Font(string name) => Resources.Load<TMP_FontAsset>(Folder + name);

        /// <inheritdoc/>
        public Material Role(string name) => Resources.Load<Material>(Folder + name);
    }
}
