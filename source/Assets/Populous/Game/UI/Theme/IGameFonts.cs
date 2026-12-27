using TMPro;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>Where the original's fonts come from: the project's assets or the player's pack (plan F18.5.3).</summary>
    public interface IGameFonts
    {
        /// <summary>The font called <paramref name="name"/> ("FrontEnd-we"), or null.</summary>
        TMP_FontAsset Font(string name);

        /// <summary>The material of the text role <paramref name="name"/> ("FrontEnd-hi"), or null. Shared: change a copy.</summary>
        Material Role(string name);
    }
}
