using System;

namespace Populous.AI.Tasks
{
    /// <summary>The handler of each task kind (one per kind; registered once, then read only).</summary>
    public sealed class AiTaskHandlers
    {
        private readonly IAiTaskHandler[] _handlers = new IAiTaskHandler[256];

        /// <summary>Registers <paramref name="handler"/> for its kind.</summary>
        /// <exception cref="ArgumentException">The kind already has a handler, or is <see cref="AiTaskKind.None"/>.</exception>
        public AiTaskHandlers Register(IAiTaskHandler handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            int kind = (int)handler.Kind;
            if (kind == 0 || _handlers[kind] != null)
            {
                throw new ArgumentException("task kind " + handler.Kind + " is none or already has a handler", nameof(handler));
            }

            _handlers[kind] = handler;
            return this;
        }

        /// <summary>The handler of <paramref name="kind"/>, or null.</summary>
        public IAiTaskHandler For(AiTaskKind kind) => _handlers[(int)kind];
    }
}
