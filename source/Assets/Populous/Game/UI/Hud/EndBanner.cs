using Populous.UI.Text;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>What the end banner shows this frame (set by the match's end sequence).</summary>
    public sealed class EndBanner
    {
        /// <summary>1 the level is won, −1 lost, 0 none.</summary>
        public int Result { get; set; }

        /// <summary>The blink is on and the summary is closed.</summary>
        public bool Visible { get; set; }
    }
}
