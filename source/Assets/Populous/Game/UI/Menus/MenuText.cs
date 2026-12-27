using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A menu label whose glyph quads always keep the font's whole SDF padding: the front-end light moves the texts' shadows
    /// (the role materials' underlay) every frame without rebuilding the meshes, so the quads must already hold the longest
    /// shadow (TMP sizes them from the underlay offset of the moment they were built).
    /// </summary>
    public sealed class MenuText : TextMeshProUGUI
    {
        /// <inheritdoc/>
        protected override float GetPaddingForMaterial()
        {
            float padding = base.GetPaddingForMaterial();
            if (m_sharedMaterial != null && m_sharedMaterial.HasProperty(ShaderUtilities.ID_GradientScale))
            {
                padding = Mathf.Max(padding, m_sharedMaterial.GetFloat(ShaderUtilities.ID_GradientScale));
                m_padding = padding;
            }

            return padding;
        }
    }
}
