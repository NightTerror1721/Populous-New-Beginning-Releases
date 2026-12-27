namespace Populous.Presentation.Entities
{
    /// <summary>Makes the presenters of one kind and counts them (the "nothing instantiated after loading" check).</summary>
    public interface IEntityViewFactory<out TPresenter> where TPresenter : class, IEntityPresenter
    {
        /// <summary>A new presenter, hidden.</summary>
        TPresenter Create();

        /// <summary>Presenters made so far.</summary>
        int Created { get; }
    }
}
