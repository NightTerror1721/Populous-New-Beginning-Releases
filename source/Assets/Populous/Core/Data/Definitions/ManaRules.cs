using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.mana</c> section: how often mana is added and what each unit type makes. The income percent and the
    /// maximum are in <see cref="GameRules"/>.
    /// </summary>
    public sealed class ManaRules : IEquatable<ManaRules>
    {
        private readonly ManaRow[] _rows;

        /// <summary>
        /// Rules: an update every <paramref name="everyTurns"/> game turns, one row per unit type (a type without a row
        /// makes none).
        /// </summary>
        /// <exception cref="ArgumentException">A period below 1, or two rows for one unit.</exception>
        public ManaRules(int everyTurns, IReadOnlyList<ManaRow> rows)
        {
            EveryTurns = everyTurns >= 1 ? everyTurns : throw new ArgumentException("economy.mana.everyTurns must be 1 or more");
            _rows = new ManaRow[rows?.Count ?? 0];
            for (int i = 0; i < _rows.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (_rows[j].Unit == rows[i].Unit)
                    {
                        throw new ArgumentException("economy.mana.rows: two rows for \"" + rows[i].Unit + "\"");
                    }
                }

                _rows[i] = rows[i];
            }
        }

        /// <summary>
        /// The original's: every 4 turns; braves 4 idle / 15 busy; warriors, spies, firewarriors 4 / 5; preachers 4 / 5 while
        /// preaching; shaman 30; the others none.
        /// </summary>
        public static ManaRules Original { get; } = new ManaRules(4, new[]
        {
            new ManaRow("brave", 4, 15, ManaBusyWhen.Order),
            new ManaRow("warrior", 4, 5, ManaBusyWhen.Order),
            new ManaRow("spy", 4, 5, ManaBusyWhen.Order),
            new ManaRow("firewarrior", 4, 5, ManaBusyWhen.Order),
            new ManaRow("preacher", 4, 5, ManaBusyWhen.Preaching),
            new ManaRow("shaman", 30, 30, ManaBusyWhen.Order),
        });

        /// <summary>Game turns between two mana updates.</summary>
        public int EveryTurns { get; }

        /// <summary>The rows.</summary>
        public IReadOnlyList<ManaRow> Rows => _rows;

        /// <inheritdoc />
        public bool Equals(ManaRules other)
        {
            if (other == null || other.EveryTurns != EveryTurns || other._rows.Length != _rows.Length)
            {
                return false;
            }

            for (int i = 0; i < _rows.Length; i++)
            {
                ManaRow a = _rows[i];
                ManaRow b = other._rows[i];
                if (a.Unit != b.Unit || a.Idle != b.Idle || a.Busy != b.Busy || a.BusyWhen != b.BusyWhen)
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as ManaRules);

        /// <inheritdoc />
        public override int GetHashCode() => (EveryTurns * 31) + _rows.Length;
    }
}
