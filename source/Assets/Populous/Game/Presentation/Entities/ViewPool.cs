using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;

namespace Populous.Presentation.Entities
{
    /// <summary>
    /// A stack of hidden presenters of one kind. <see cref="Take"/> creates only when it is empty, and logs each time that
    /// happens after loading (it means the prewarm was too small).
    /// </summary>
    public sealed class ViewPool<TPresenter> : IViewPool where TPresenter : class, IEntityPresenter
    {
        private const string Category = "views";

        private readonly IEntityViewFactory<TPresenter> _factory;
        private readonly Stack<TPresenter> _free;
        private readonly ILog _log;
        private readonly string _name;

        public ViewPool(IEntityViewFactory<TPresenter> factory, int prewarm, ILog log = null, string name = null)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _free = new Stack<TPresenter>(Math.Max(prewarm, 16));
            _log = log;
            _name = name ?? typeof(TPresenter).Name;
            Prewarm(prewarm);
        }

        /// <inheritdoc />
        public int Available => _free.Count;

        /// <inheritdoc />
        public int Created => _factory.Created;

        /// <summary>Times <see cref="Take"/> had to create (outside <see cref="Prewarm"/>).</summary>
        public int Growths { get; private set; }

        /// <summary>A hidden presenter.</summary>
        public TPresenter Take()
        {
            if (_free.Count > 0)
            {
                return _free.Pop();
            }

            Growths++;
            if (_log != null && _log.IsEnabled(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, Category, _name + " pool was empty: created view " + (_factory.Created + 1) + " after loading");
            }

            return _factory.Create();
        }

        /// <summary>Hides <paramref name="presenter"/> and keeps it.</summary>
        public void Return(TPresenter presenter)
        {
            if (presenter == null)
            {
                return;
            }

            presenter.Hide();
            _free.Push(presenter);
        }

        /// <inheritdoc />
        public void Prewarm(int total)
        {
            while (_factory.Created < total)
            {
                TPresenter presenter = _factory.Create();
                presenter.Hide();
                _free.Push(presenter);
            }
        }

        IEntityPresenter IViewPool.Take() => Take();

        void IViewPool.Return(IEntityPresenter presenter) => Return((TPresenter)presenter);
    }
}
