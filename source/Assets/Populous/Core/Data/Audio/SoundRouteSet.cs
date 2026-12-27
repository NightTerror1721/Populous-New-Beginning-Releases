using System;
using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>The rules of <c>Content/Audio/routes.json</c> (plan F14.5), in file order.</summary>
    public sealed class SoundRouteSet
    {
        /// <summary>A set.</summary>
        public SoundRouteSet(IReadOnlyList<SoundRoute> routes)
        {
            Routes = routes ?? throw new ArgumentNullException(nameof(routes));
        }

        /// <summary>The rules.</summary>
        public IReadOnlyList<SoundRoute> Routes { get; }
    }
}
