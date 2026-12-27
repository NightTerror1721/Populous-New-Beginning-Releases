using Populous.Data.Generation.Types;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The shipped terrain algorithms by name (plan F19.6 §3.5). A map type of <c>map-types.json</c> names one; mods
    /// reuse them with other defaults. A new algorithm needs code: add a class in <c>Types/</c> and a case here.
    /// </summary>
    public static class MapTypeAlgorithms
    {
        /// <summary>The registered names, in menu order.</summary>
        public static readonly string[] Names =
        {
            "Pangea", "Volcanic", "Ranges", "Plains", "Rivers", "Lakes", "Dunes", "Mesas", "Fjords", "Marsh",
            "Shattered", "Atolls", "Belt", "Canals", "Strait", "Inland", "Caldera", "Peninsulas",
        };

        /// <summary>True when <paramref name="name"/> is a registered algorithm.</summary>
        public static bool IsKnown(string name) => Create(name) != null;

        /// <summary>A new instance of the algorithm <paramref name="name"/>, or null when unknown.</summary>
        public static IMapTypeAlgorithm Create(string name)
        {
            switch (name)
            {
                case "Pangea": return new PangeaAlgorithm();
                case "Volcanic": return new VolcanicAlgorithm();
                case "Ranges": return new RangesAlgorithm();
                case "Plains": return new PlainsAlgorithm();
                case "Rivers": return new RiversAlgorithm();
                case "Lakes": return new LakesAlgorithm();
                case "Dunes": return new DunesAlgorithm();
                case "Mesas": return new MesasAlgorithm();
                case "Fjords": return new FjordsAlgorithm();
                case "Marsh": return new MarshAlgorithm();
                case "Shattered": return new ShatteredAlgorithm();
                case "Atolls": return new AtollsAlgorithm();
                case "Belt": return new BeltAlgorithm();
                case "Canals": return new CanalsAlgorithm();
                case "Strait": return new StraitAlgorithm();
                case "Inland": return new InlandAlgorithm();
                case "Caldera": return new CalderaAlgorithm();
                case "Peninsulas": return new PeninsulasAlgorithm();
                default: return null;
            }
        }
    }
}
