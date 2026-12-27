using System;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Tribes;
using QFSW.QC;

namespace Populous.DevConsole.Tribes
{
    /// <summary>
    /// Console commands to read the tribes' economy (plan F9.10): <c>tribe.mana</c> and <c>tribe.show</c>. Read-only: the
    /// numbers come from the match on screen.
    /// </summary>
    public sealed class TribeConsoleCommands
    {
        private readonly IWorldView _world;

        /// <summary>Commands over the match seen through <paramref name="world"/>.</summary>
        public TribeConsoleCommands(IWorldView world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The mana of every tribe in play.</summary>
        [Command("tribe.mana", "Lists the mana of every tribe in play", MonoTargetType.Registry)]
        public string Mana()
        {
            var text = new StringBuilder();
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                ref readonly TribeEconomyState state = ref _world.Tribes[TribeId.FromRaw(raw)];
                if (state.InPlay)
                {
                    text.Append("tribe ").Append(raw.ToString(CultureInfo.InvariantCulture)).Append(": ")
                        .Append(state.Mana.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
            }

            return text.Length == 0 ? "no tribe in play" : text.ToString();
        }

        /// <summary>The economy of tribe <paramref name="tribe"/>.</summary>
        [Command("tribe.show", "Shows tribe t's mana, people, growth count / cap, housing, max population, plans and buildings", MonoTargetType.Registry)]
        public string Show(int tribe)
        {
            if (tribe < 1 || tribe > TribeId.MaxTribes)
            {
                return "tribe must be 1 … " + TribeId.MaxTribes.ToString(CultureInfo.InvariantCulture);
            }

            TribeId id = TribeId.FromRaw(tribe);
            ref readonly TribeEconomyState state = ref _world.Tribes[id];
            if (!state.InPlay)
            {
                return "tribe " + tribe.ToString(CultureInfo.InvariantCulture) + " is not in play";
            }

            return "tribe " + tribe.ToString(CultureInfo.InvariantCulture)
                + ": mana " + state.Mana.ToString(CultureInfo.InvariantCulture)
                + ", people " + state.People.ToString(CultureInfo.InvariantCulture)
                + ", growth count " + state.GrowthPeople.ToString(CultureInfo.InvariantCulture) + " / " + _world.Tribes.PeopleCap(id).ToString(CultureInfo.InvariantCulture)
                + ", housing " + _world.Tribes.BaseHousing.ToString(CultureInfo.InvariantCulture) + " + " + state.Housing.ToString(CultureInfo.InvariantCulture)
                + ", max " + (state.MaxPopulation == 0 ? "none" : state.MaxPopulation.ToString(CultureInfo.InvariantCulture))
                + (state.Defeated ? ", defeated" : string.Empty)
                + ", plans " + state.PlansInProgress.ToString(CultureInfo.InvariantCulture)
                + ", buildings " + state.Buildings.ToString(CultureInfo.InvariantCulture)
                + (_world.Tribes.CanGrow(id) ? ", can grow" : ", cannot grow");
        }
    }
}
