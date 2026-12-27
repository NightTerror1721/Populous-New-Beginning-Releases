namespace Populous.UI.Hud
{
    /// <summary>
    /// One part of the HUD's logic (plan F13 D2): plain C#, testable without a scene. It reads <see cref="HudContext.World"/>,
    /// compares the versions it saw with the current ones and only then rebuilds its view model and pushes it to its view;
    /// presses go out as commands or port calls. <see cref="Tick"/> runs every frame and must not allocate.
    /// </summary>
    public interface IHudPresenter
    {
        /// <summary>Starts presenting <paramref name="context"/> (a match was bound or the theme changed).</summary>
        void Bind(HudContext context);

        /// <summary>Refreshes from the world when its data changed; animations run on <paramref name="realTime"/> (seconds).</summary>
        void Tick(double realTime);

        /// <summary>Stops presenting (match ended); the view is left empty.</summary>
        void Unbind();
    }
}
