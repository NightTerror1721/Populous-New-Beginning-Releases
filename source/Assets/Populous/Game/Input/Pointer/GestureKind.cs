namespace Populous.Input.Pointer
{
    /// <summary>What a pointer button did this frame (plan F6.4).</summary>
    public enum GestureKind : byte
    {
        /// <summary>Nothing to report.</summary>
        None = 0,

        /// <summary>Released without becoming a drag.</summary>
        Click = 1,

        /// <summary>The ground point under the pointer moved past the threshold: a box starts.</summary>
        DragStart = 2,

        /// <summary>Each later frame of the drag.</summary>
        DragUpdate = 3,

        /// <summary>Released while dragging.</summary>
        DragEnd = 4,

        /// <summary>The press was abandoned (focus lost, the other button pressed, the console opened).</summary>
        Cancel = 5,

        /// <summary>A second click soon after the first and near it (plan D22).</summary>
        DoubleClick = 6,
    }
}
