using System.Collections.Generic;
using Populous.App.Content;
using Populous.App.Matches;
using Populous.App.Settings;
using Populous.Data.Content;
using Populous.Data.Ui;
using Populous.Input.Controls;
using Populous.UI.Hud.Rendering;
using Populous.UI.Menus;
using Populous.UI.Text;
using Populous.UI.Theme;
using Populous.UI.Tooltips;
using UnityEngine;

namespace Populous.App.Flow
{
    /// <summary>The baked levels as menu rows (<c>id</c>, <c>name</c>, <c>number</c>).</summary>
    public sealed class LevelRows : IMenuRows
    {
        private IReadOnlyList<string> _ids;

        /// <inheritdoc/>
        public int Count => Ids.Count;

        /// <inheritdoc/>
        public int Version { get; private set; }

        private IReadOnlyList<string> Ids
        {
            get
            {
                if (_ids == null)
                {
                    _ids = BakedContentReader.ListLevels();
                    Version++;
                }

                return _ids;
            }
        }

        /// <inheritdoc/>
        public string Cell(int row, string column)
        {
            string id = Ids[row];
            switch (column)
            {
                case "id":
                    return id;
                case "number":
                    return (row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                default:
                    return id.Replace('-', ' ').ToUpperInvariant();
            }
        }
    }
}
