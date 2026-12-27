using System;
using Populous.Presentation.Entities;

namespace Populous.Presentation.People
{
    /// <summary>Makes hidden <see cref="PersonView"/>s drawing into one context; the registry prewarms it when a match is shown.</summary>
    public sealed class PersonViewFactory : IEntityViewFactory<PersonView>
    {
        private readonly PersonViewContext _context;

        public PersonViewFactory(PersonViewContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <inheritdoc />
        public int Created { get; private set; }

        /// <inheritdoc />
        public PersonView Create()
        {
            Created++;
            return new PersonView(_context);
        }
    }
}
