using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;

namespace Populous.Presentation.Entities
{
    /// <summary>The untyped side of a <see cref="ViewPool{TPresenter}"/>, for the registry.</summary>
    public interface IViewPool
    {
        /// <summary>A hidden presenter; made only when none is free.</summary>
        IEntityPresenter Take();

        /// <summary>Hides a presenter and keeps it for later.</summary>
        void Return(IEntityPresenter presenter);

        /// <summary>Makes presenters until <paramref name="total"/> exist (loading only).</summary>
        void Prewarm(int total);

        /// <summary>Free presenters.</summary>
        int Available { get; }

        /// <summary>Presenters the factory made.</summary>
        int Created { get; }
    }
}
