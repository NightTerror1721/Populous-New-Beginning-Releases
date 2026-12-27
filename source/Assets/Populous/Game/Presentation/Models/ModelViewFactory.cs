using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>Makes hidden <see cref="ModelView"/>s of one kind under one parent; the registry prewarms it when a match is shown.</summary>
    public sealed class ModelViewFactory : IEntityViewFactory<ModelView>
    {
        private readonly ModelViewContext _context;
        private readonly EntityKind _kind;
        private readonly Transform _parent;

        public ModelViewFactory(ModelViewContext context, EntityKind kind, Transform parent)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            if (kind != EntityKind.Scenery && kind != EntityKind.Building && kind != EntityKind.Vehicle)
            {
                throw new ArgumentException("model views draw scenery and buildings, not " + kind, nameof(kind));
            }

            _kind = kind;
            _parent = parent;
        }

        /// <inheritdoc />
        public int Created { get; private set; }

        /// <inheritdoc />
        public ModelView Create()
        {
            var item = new GameObject(_kind == EntityKind.Building ? "Building" : _kind == EntityKind.Vehicle ? "Vehicle" : "Scenery");
            item.SetActive(false);
            item.transform.SetParent(_parent, false);
            var view = item.AddComponent<ModelView>();
            view.Initialise(_context, _kind);
            Created++;
            return view;
        }
    }
}
