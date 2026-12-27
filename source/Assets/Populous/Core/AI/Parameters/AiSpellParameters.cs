using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the Spells and Shaman managers' parameters (plan F15.9), resolved once from the catalog.</summary>
    public sealed class AiSpellParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiSpellParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            CastDelay = catalog.Require("castDelay");
            MinValue = catalog.Require("minValue");
            OpenerMinPercent = catalog.Require("openerMinPercent");
            SpellSaving = catalog.Require("spellSaving");
            SpellSavingFloor = catalog.Require("spellSavingFloor");
            HeldOpenerFloor = catalog.Require("heldOpenerFloor");
            AimPatience = catalog.Require("aimPatience");
            AimSpread = catalog.Require("aimSpread");
            FriendlyFire = catalog.Require("friendlyFire");
            ReserveCharges = catalog.Require("reserveCharges");
            MinPeopleToCast = catalog.Require("minPeopleToCast");
            RetreatHealth = catalog.Require("retreatHealth");
            ChargeHysteresis = catalog.Require("chargeHysteresis");
            ChargePlanning = catalog.Require("chargePlanning");
            ChargePlanningRoll = catalog.Require("chargePlanningRoll");
            MaxCharging = catalog.Require("maxCharging");
            Standoff = catalog.Require("standoff");
            CastInitiative = catalog.Require("castInitiative");
            ApproachCells = catalog.Require("approachCells");
            Armageddon = catalog.Require("armageddon");
            ArmageddonWinChance = catalog.Require("armageddonWinChance");
        }

        /// <summary><c>armageddon</c>: the AI may cast Armageddon (0 = never; plan F11.5 D15).</summary>
        public int Armageddon { get; }

        /// <summary><c>armageddonWinChance</c>: least forecast chance to win, in percent, to cast Armageddon.</summary>
        public int ArmageddonWinChance { get; }

        /// <summary><c>castInitiative</c>.</summary>
        public int CastInitiative { get; }

        /// <summary><c>approachCells</c>.</summary>
        public int ApproachCells { get; }

        /// <summary><c>castDelay</c>.</summary>
        public int CastDelay { get; }

        /// <summary><c>minValue</c>.</summary>
        public int MinValue { get; }

        /// <summary><c>openerMinPercent</c>.</summary>
        public int OpenerMinPercent { get; }

        /// <summary>spellSaving: ticks ahead the tribe saves mana for its best opener (magic style; 0 = off).</summary>
        public int SpellSaving { get; }

        /// <summary>spellSavingFloor: least value per mana of a saved-for opener and of a saved charge.</summary>
        public int SpellSavingFloor { get; }

        /// <summary>heldOpenerFloor: least value per mana of a held opener cast at enemies in range (0 = only with waves).</summary>
        public int HeldOpenerFloor { get; }

        /// <summary>aimPatience: percent of the best place's value a held big spell's own must reach (0 = any will do).</summary>
        public int AimPatience { get; }

        /// <summary>aimSpread: cells round a wave's target where its opener looks for the best place (0 = the target itself).</summary>
        public int AimSpread { get; }

        /// <summary><c>friendlyFire</c>.</summary>
        public int FriendlyFire { get; }

        /// <summary><c>reserveCharges</c>.</summary>
        public int ReserveCharges { get; }

        /// <summary><c>minPeopleToCast</c>.</summary>
        public int MinPeopleToCast { get; }

        /// <summary><c>retreatHealth</c>.</summary>
        public int RetreatHealth { get; }

        /// <summary><c>chargeHysteresis</c>.</summary>
        public int ChargeHysteresis { get; }

        /// <summary><c>chargePlanning</c>.</summary>
        public int ChargePlanning { get; }

        /// <summary><c>chargePlanningRoll</c>.</summary>
        public int ChargePlanningRoll { get; }

        /// <summary><c>maxCharging</c>.</summary>
        public int MaxCharging { get; }

        /// <summary><c>standoff</c>.</summary>
        public int Standoff { get; }
    }
}
