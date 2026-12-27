using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Inspection
{
    /// <summary>
    /// An invisible raycast target with no mesh: put on the scroll view's viewport so the wheel and drags over rows with no
    /// background (log lines, paragraphs, the gaps between rows) reach its ScrollRect instead of the panel behind it.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class InspectorHitArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vertices) => vertices.Clear();
    }
}
