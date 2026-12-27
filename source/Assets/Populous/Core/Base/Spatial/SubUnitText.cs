using System.Globalization;

namespace Populous.Core.Spatial
{
    /// <summary>Formats a sub-unit value (1/256 of a world unit) as decimal world units, without floating point.</summary>
    internal static class SubUnitText
    {
        /// <summary>"840", "17.5", "-0.0039": up to four decimals, truncated, invariant culture (allocates).</summary>
        public static string Format(int raw)
        {
            long magnitude = raw < 0 ? -(long)raw : raw;
            long whole = magnitude >> WorldCoord.SubUnitBits;
            long decimals = ((magnitude & (WorldCoord.SubUnitsPerUnit - 1)) * 10000) >> WorldCoord.SubUnitBits;

            string sign = raw < 0 ? "-" : "";
            string wholeText = whole.ToString(CultureInfo.InvariantCulture);
            if (decimals == 0)
            {
                return sign + wholeText;
            }
            return sign + wholeText + "." + decimals.ToString("D4", CultureInfo.InvariantCulture).TrimEnd('0');
        }
    }
}
