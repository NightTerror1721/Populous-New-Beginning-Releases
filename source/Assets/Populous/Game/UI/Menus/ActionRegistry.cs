using System;
using System.Collections.Generic;
using Populous.Data.Ui;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The actions and conditions screens may name (plan F13.9a). Built in: <c>menu.back</c>, <c>menu.open:&lt;screen&gt;</c>,
    /// <c>menu.close:&lt;screen&gt;</c>, <c>menu.closeAll</c>. A condition (<c>visibleIf</c> / <c>enabledIf</c>) is a named
    /// question with an optional argument; an unknown condition holds (with a warning once), so a screen still opens.
    /// </summary>
    public sealed class ActionRegistry
    {
        private readonly Dictionary<string, IMenuAction> _actions = new Dictionary<string, IMenuAction>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<string, bool>> _conditions = new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal);

        /// <summary>A registry with the built-in menu actions.</summary>
        public ActionRegistry()
        {
            Register("menu.back", (c, arg) => c.Stack.Back());
            Register("menu.open", (c, arg) => c.Stack.Open(arg));
            Register("menu.close", (c, arg) => c.Stack.Close(arg ?? c.Screen?.Id));
            Register("menu.closeAll", (c, arg) => c.Stack.CloseAll());
        }

        /// <summary>Raised when an unknown action or condition is named (once per id).</summary>
        public event Action<string> Unknown;

        /// <summary>Registers (or replaces) <paramref name="action"/>.</summary>
        public void Register(IMenuAction action)
        {
            if (action == null || string.IsNullOrEmpty(action.Id))
            {
                throw new ArgumentException("an action needs an id", nameof(action));
            }

            _actions[action.Id] = action;
        }

        /// <summary>Registers (or replaces) action <paramref name="id"/>.</summary>
        public void Register(string id, Action<MenuContext, string> run) => Register(new DelegateAction(id, run));

        /// <summary>Registers (or replaces) condition <paramref name="id"/>.</summary>
        public void RegisterCondition(string id, Func<string, bool> test) =>
            _conditions[id ?? throw new ArgumentNullException(nameof(id))] = test ?? throw new ArgumentNullException(nameof(test));

        /// <summary>Removes action or condition <paramref name="id"/> (a match that ends takes its own).</summary>
        public void Unregister(string id)
        {
            _actions.Remove(id);
            _conditions.Remove(id);
        }

        /// <summary>True when action <paramref name="id"/> (name only) is registered.</summary>
        public bool Contains(string id) => id != null && _actions.ContainsKey(id);

        /// <summary>Runs <paramref name="action"/> (<c>id[:arg]</c>); false when unknown.</summary>
        public bool Run(string action, in MenuContext context)
        {
            string id = ScreenCatalog.ActionName(action);
            if (!_actions.TryGetValue(id, out IMenuAction a))
            {
                Warn(id);
                return false;
            }

            a.Run(in context, ScreenCatalog.ActionArgument(action));
            return true;
        }

        /// <summary>Whether condition <paramref name="condition"/> (<c>id[:arg]</c>, <c>!</c> negates) holds; null or empty holds.</summary>
        public bool Holds(string condition)
        {
            if (string.IsNullOrEmpty(condition))
            {
                return true;
            }

            bool negate = condition[0] == '!';
            string body = negate ? condition.Substring(1) : condition;
            string id = ScreenCatalog.ActionName(body);
            if (!_conditions.TryGetValue(id, out Func<string, bool> test))
            {
                Warn(id);
                return true;
            }

            return test(ScreenCatalog.ActionArgument(body)) != negate;
        }

        private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);

        private void Warn(string id)
        {
            if (_warned.Add(id))
            {
                Unknown?.Invoke(id);
            }
        }

        private sealed class DelegateAction : IMenuAction
        {
            private readonly Action<MenuContext, string> _run;

            public DelegateAction(string id, Action<MenuContext, string> run)
            {
                Id = id;
                _run = run ?? throw new ArgumentNullException(nameof(run));
            }

            public string Id { get; }

            public void Run(in MenuContext c, string arg) => _run(c, arg);
        }
    }
}
