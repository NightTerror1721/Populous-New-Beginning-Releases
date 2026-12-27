using System;
using System.Collections.Generic;

namespace Populous.UI.Menus
{
    /// <summary>Rows of a data source a list, grid or table shows (plan F13.9a, D21): levels, mods, saves, stats.</summary>
    public interface IMenuRows
    {
        /// <summary>Row count.</summary>
        int Count { get; }

        /// <summary>Grows when the rows change.</summary>
        int Version { get; }

        /// <summary>The value of <paramref name="column"/> in row <paramref name="row"/> (<c>name</c>, <c>id</c>, <c>enabled</c>…), or null.</summary>
        string Cell(int row, string column);
    }
}
