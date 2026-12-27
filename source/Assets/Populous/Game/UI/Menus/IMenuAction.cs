using System;
using System.Collections.Generic;
using Populous.Data.Ui;

namespace Populous.UI.Menus
{
    /// <summary>An action a screen may name (plan F13.9a): registered from C# (or Lua later), never written in data.</summary>
    public interface IMenuAction
    {
        /// <summary>Its id (<c>menu.back</c>, <c>match.quit</c>…).</summary>
        string Id { get; }

        /// <summary>Runs it with the argument after <c>:</c> (or null).</summary>
        void Run(in MenuContext c, string arg);
    }
}
