namespace Populous.Presentation.Selection
{
    /// <summary>A view the pointer can pick: it knows its rectangle on screen this frame (plan F6.3).</summary>
    public interface IScreenPickable
    {
        /// <summary>The view's rectangle on screen; false when it is not drawn this frame.</summary>
        bool TryGetScreenRect(in ScreenProjector projector, out ScreenRect rect);
    }
}
