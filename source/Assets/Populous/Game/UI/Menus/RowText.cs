using System;
using System.Collections.Generic;
using System.Text;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>Row value substitution for row templates: <c>{row.name}</c> → the row's <c>name</c> cell.</summary>
    public static class RowText
    {
        [ThreadStatic]
        private static StringBuilder s_builder;

        /// <summary><paramref name="template"/> with every <c>{row.x}</c> replaced by row <paramref name="row"/>'s cell <c>x</c>.</summary>
        public static string Substitute(string template, IMenuRows rows, int row)
        {
            if (template == null || template.IndexOf("{row.", StringComparison.Ordinal) < 0)
            {
                return template;
            }

            StringBuilder b = s_builder ??= new StringBuilder(64);
            b.Clear();
            int i = 0;
            while (i < template.Length)
            {
                int open = template.IndexOf("{row.", i, StringComparison.Ordinal);
                int close = open < 0 ? -1 : template.IndexOf('}', open);
                if (open < 0 || close < 0)
                {
                    b.Append(template, i, template.Length - i);
                    break;
                }

                b.Append(template, i, open - i);
                string column = template.Substring(open + 5, close - open - 5);
                b.Append(rows != null && row >= 0 && row < rows.Count ? rows.Cell(row, column) : null);
                i = close + 1;
            }

            return b.ToString();
        }
    }
}
