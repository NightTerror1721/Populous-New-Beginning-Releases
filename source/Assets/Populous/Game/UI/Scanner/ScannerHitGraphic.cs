using System;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Populous.UI.Scanner
{
    /// <summary>An invisible graphic that only takes the pointer for <see cref="ScannerInput"/>.</summary>
    [RequireComponent(typeof(CanvasRenderer))] // the raycaster reads it (cull)
    public sealed class ScannerHitGraphic : Graphic
    {
        /// <inheritdoc/>
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }
}
