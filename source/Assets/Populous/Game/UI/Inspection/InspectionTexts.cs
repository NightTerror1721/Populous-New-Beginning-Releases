using System;
using System.Collections.Generic;
using Populous.Core.Inspection;
using Populous.UI.Debug;
using Populous.UI.Text;

namespace Populous.UI.Inspection
{
    /// <summary>
    /// Turns an inspection sheet's keys and values into text without allocating once warm: keys are looked up in the
    /// <c>Ui</c> table (<c>spell:&lt;id&gt;</c> and <c>building:&lt;id&gt;</c> name a spell's or a building's original text),
    /// cached until the language changes; values are written into a <see cref="CharBuffer"/> with their unit (ticks as
    /// seconds or minutes, a clock as m:ss, a tribe with its colour). Templates name values with <c>{0}</c>…<c>{4}</c>.
    /// </summary>
    public sealed class InspectionTexts
    {
        /// <summary>Colours of tribes 1-8 (rich-text hex), as the mockup and the scanner show them.</summary>
        public static readonly string[] TribeColours =
        {
            "#a0a4ab", "#3d7bff", "#e0473f", "#e8c43a", "#3fae57", "#3cc6d0", "#c060d8", "#8a8f99", "#f08a2c",
        };

        private const string SpellPrefix = "spell:";
        private const string BuildingPrefix = "building:";

        private readonly ITextSource _source;
        private readonly Dictionary<string, string> _cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private int _version = int.MinValue;

        /// <summary>Texts read from <paramref name="source"/> (null: every key is shown as itself).</summary>
        public InspectionTexts(ITextSource source)
        {
            _source = source;
        }

        /// <summary>The text of <paramref name="key"/> (null: empty; a missing entry: the key itself).</summary>
        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (_source == null)
            {
                return key;
            }

            if (_source.Version != _version)
            {
                _cache.Clear();
                _version = _source.Version;
            }

            if (_cache.TryGetValue(key, out string text))
            {
                return text;
            }

            text = _source.Get(Resolve(key));
            if (string.IsNullOrEmpty(text))
            {
                text = key;
            }

            _cache[key] = text;
            return text;
        }

        /// <summary>Writes <paramref name="template"/>'s text with <c>{n}</c> replaced by value n of <paramref name="item"/>.</summary>
        public void AppendTemplate(CharBuffer into, string key, in InspectionItem item, int ticksPerSecond)
        {
            string template = Get(key);
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (c == '{' && i + 2 < template.Length && template[i + 2] == '}' && template[i + 1] >= '0' && template[i + 1] <= '9')
                {
                    AppendValue(into, item.Value(template[i + 1] - '0'), ticksPerSecond);
                    i += 2;
                    continue;
                }

                into.Append(c);
            }
        }

        /// <summary>Writes <paramref name="value"/> with its unit (nothing for none).</summary>
        public void AppendValue(CharBuffer into, InspectionValue value, int ticksPerSecond)
        {
            switch (value.Unit)
            {
                case InspectionUnit.None:
                    return;
                case InspectionUnit.Count:
                    into.Append(value.Number);
                    return;
                case InspectionUnit.Percent:
                    into.Append(value.Number).Append('%');
                    return;
                case InspectionUnit.Cells:
                    AppendUnit(into, "insp.unit.cells", value.Number);
                    return;
                case InspectionUnit.Turns:
                    AppendUnit(into, "insp.unit.turns", value.Number);
                    return;
                case InspectionUnit.Ticks:
                    AppendDuration(into, value.Number, Math.Max(1, ticksPerSecond));
                    return;
                case InspectionUnit.Clock:
                    AppendClock(into, value.Number, Math.Max(1, ticksPerSecond));
                    return;
                case InspectionUnit.Flag:
                    into.Append(Get(value.Number != 0 ? "insp.yes" : "insp.no"));
                    return;
                case InspectionUnit.Tribe:
                    AppendTribe(into, (int)value.Number);
                    return;
                case InspectionUnit.Key:
                    into.Append(Get(value.Text));
                    return;
                default:
                    into.Append(value.Text);
                    return;
            }
        }

        /// <summary>Writes tribe <paramref name="raw"/>'s name with a dot of its colour (0: neutral).</summary>
        public void AppendTribe(CharBuffer into, int raw)
        {
            if (raw <= 0)
            {
                into.Append(Get("insp.neutral"));
                return;
            }

            into.Append("<color=").Append(TribeColours[raw < TribeColours.Length ? raw : 0]).Append(">●</color> ");
            AppendUnit(into, "insp.tribe", raw);
        }

        // A template with one {0} replaced by a number ("{0} cells").
        private void AppendUnit(CharBuffer into, string key, long number)
        {
            string template = Get(key);
            int at = template.IndexOf("{0}", StringComparison.Ordinal);
            if (at < 0)
            {
                into.Append(number).Append(' ').Append(template);
                return;
            }

            for (int i = 0; i < at; i++)
            {
                into.Append(template[i]);
            }

            into.Append(number);
            for (int i = at + 3; i < template.Length; i++)
            {
                into.Append(template[i]);
            }
        }

        // Under a minute: seconds with one decimal unless whole ("2.5 s"); else "3 min 20 s" ("3 min" when whole).
        private static void AppendDuration(CharBuffer into, long ticks, int perSecond)
        {
            if (ticks < 0)
            {
                into.Append('-');
                ticks = -ticks;
            }

            long seconds = ticks / perSecond;
            if (seconds < 60)
            {
                long tenths = ticks * 10 / perSecond;
                if (tenths % 10 == 0)
                {
                    into.Append(seconds).Append(" s");
                }
                else
                {
                    into.AppendDecimal(tenths, 1).Append(" s");
                }

                return;
            }

            into.Append(seconds / 60).Append(" min");
            if (seconds % 60 != 0)
            {
                into.Append(' ').Append(seconds % 60).Append(" s");
            }
        }

        // m:ss, or h:mm:ss past an hour.
        private static void AppendClock(CharBuffer into, long tick, int perSecond)
        {
            long seconds = Math.Max(0, tick) / perSecond;
            long hours = seconds / 3600;
            long minutes = seconds / 60 % 60;
            if (hours > 0)
            {
                into.Append(hours).Append(':');
                Two(into, minutes);
            }
            else
            {
                into.Append(minutes);
            }

            into.Append(':');
            Two(into, seconds % 60);
        }

        private static void Two(CharBuffer into, long value)
        {
            if (value < 10)
            {
                into.Append('0');
            }

            into.Append(value);
        }

        private static TextKey Resolve(string key)
        {
            if (key.StartsWith(SpellPrefix, StringComparison.Ordinal))
            {
                return PanelTooltipTexts.Spell(key.Substring(SpellPrefix.Length));
            }

            if (key.StartsWith(BuildingPrefix, StringComparison.Ordinal))
            {
                return PanelTooltipTexts.Building(key.Substring(BuildingPrefix.Length));
            }

            return TextKey.Ui(key);
        }
    }
}
