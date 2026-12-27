using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the Military manager's and the squads' parameters (plan F15.8), resolved once from the catalog.</summary>
    public sealed class AiMilitaryParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiMilitaryParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            MaxAttacks = catalog.Require("maxAttacks");
            FirstAttackAfter = catalog.Require("firstAttackAfter");
            WaveInterval = catalog.Require("waveInterval");
            RaidStartAfter = catalog.Require("raidStartAfter");
            RaidCooldown = catalog.Require("raidCooldown");
            WaveGrowth = catalog.Require("waveGrowth");
            MaxWaveSize = catalog.Require("maxWaveSize");
            MinForceRatio = catalog.Require("minForceRatio");
            BandSizeMin = catalog.Require("bandSizeMin");
            BandSizeMax = catalog.Require("bandSizeMax");
            BraveShare = catalog.Require("braveShare");
            BraveUse = catalog.Require("braveUse");
            GatherPercent = catalog.Require("gatherPercent");
            GatherTimeout = catalog.Require("gatherTimeout");
            EmbarkTimeout = catalog.Require("embarkTimeout");
            EmbarkFetchCells = catalog.Require("embarkFetchCells");
            EmbarkRetryDelay = catalog.Require("embarkRetryDelay");
            OpenerSpendCells = catalog.Require("openerSpendCells");
            RegroupDistance = catalog.Require("regroupDistance");
            EngageRadius = catalog.Require("engageRadius");
            RetreatAt = catalog.Require("retreatAt");
            RetreatDiscipline = catalog.Require("retreatDiscipline");
            RetreatBalance = catalog.Require("retreatBalance");
            PursuitCells = catalog.Require("pursuitCells");
            HuntRemnant = catalog.Require("huntRemnant");
            FinishPeople = catalog.Require("finishPeople");
            PrepTimeout = catalog.Require("prepTimeout");
            TacticRetryDelay = catalog.Require("tacticRetryDelay");
            ClusterValue = catalog.Require("clusterValue");
            DetachSize = catalog.Require("detachSize");
            FocusFire = catalog.Require("focusFire");
            MicroQuality = catalog.Require("microQuality");
            IntervalShrink = catalog.Require("intervalShrink");
            WaveSync = catalog.Require("waveSync");
            FinaleAt = catalog.Require("finaleAt");
            PressRatio = catalog.Require("pressRatio");
            TelegraphTime = catalog.Require("telegraphTime");
            MaxWaveRatio = catalog.Require("maxWaveRatio");
            ShamanJoins = catalog.Require("shamanJoins");
            MaxAttackSpells = catalog.Require("maxAttackSpells");
            BuffUse = catalog.Require("buffUse");
            ModeFoot = catalog.Require("modeFoot");
            ModeBoat = catalog.Require("modeBoat");
            ModeBalloon = catalog.Require("modeBalloon");
            ModeBridge = catalog.Require("modeBridge");
            ModePass = catalog.Require("modePass");
            OtherWays = catalog.Require("otherWays");
            OtherWaysPeople = catalog.Require("otherWaysPeople");
            RoutePlanning = catalog.Require("routePlanning");
            TransitAvoid = catalog.Require("transitAvoid");
        }

        /// <summary><c>maxAttacks</c>.</summary>
        public int MaxAttacks { get; }

        /// <summary><c>pressRatio</c>.</summary>
        public int PressRatio { get; }

        /// <summary><c>firstAttackAfter</c>.</summary>
        public int FirstAttackAfter { get; }

        /// <summary><c>waveInterval</c>.</summary>
        public int WaveInterval { get; }

        /// <summary><c>raidStartAfter</c>.</summary>
        public int RaidStartAfter { get; }

        /// <summary><c>raidCooldown</c>.</summary>
        public int RaidCooldown { get; }

        /// <summary><c>waveGrowth</c>.</summary>
        public int WaveGrowth { get; }

        /// <summary><c>maxWaveSize</c>.</summary>
        public int MaxWaveSize { get; }

        /// <summary><c>minForceRatio</c>.</summary>
        public int MinForceRatio { get; }

        /// <summary><c>bandSizeMin</c>.</summary>
        public int BandSizeMin { get; }

        /// <summary><c>bandSizeMax</c>.</summary>
        public int BandSizeMax { get; }

        /// <summary><c>braveShare</c>.</summary>
        public int BraveShare { get; }

        /// <summary><c>braveUse</c>.</summary>
        public int BraveUse { get; }

        /// <summary><c>gatherPercent</c>.</summary>
        public int GatherPercent { get; }

        /// <summary><c>gatherTimeout</c>.</summary>
        public int GatherTimeout { get; }

        /// <summary><c>embarkTimeout</c>.</summary>
        public int EmbarkTimeout { get; }

        /// <summary><c>embarkFetchCells</c>.</summary>
        public int EmbarkFetchCells { get; }

        /// <summary><c>embarkRetryDelay</c>.</summary>
        public int EmbarkRetryDelay { get; }

        /// <summary><c>openerSpendCells</c>.</summary>
        public int OpenerSpendCells { get; }

        /// <summary><c>regroupDistance</c>.</summary>
        public int RegroupDistance { get; }

        /// <summary><c>engageRadius</c>.</summary>
        public int EngageRadius { get; }

        /// <summary><c>retreatAt</c>.</summary>
        public int RetreatAt { get; }

        /// <summary><c>retreatDiscipline</c>.</summary>
        public int RetreatDiscipline { get; }

        /// <summary><c>retreatBalance</c>.</summary>
        public int RetreatBalance { get; }

        /// <summary><c>pursuitCells</c>.</summary>
        public int PursuitCells { get; }

        /// <summary><c>finishPeople</c>.</summary>
        public int FinishPeople { get; }

        /// <summary><c>huntRemnant</c>.</summary>
        public int HuntRemnant { get; }

        /// <summary><c>prepTimeout</c>.</summary>
        public int PrepTimeout { get; }

        /// <summary><c>tacticRetryDelay</c>.</summary>
        public int TacticRetryDelay { get; }

        /// <summary><c>clusterValue</c>.</summary>
        public int ClusterValue { get; }

        /// <summary><c>detachSize</c>.</summary>
        public int DetachSize { get; }

        /// <summary><c>focusFire</c>.</summary>
        public int FocusFire { get; }

        /// <summary><c>microQuality</c>.</summary>
        public int MicroQuality { get; }

        /// <summary><c>intervalShrink</c>.</summary>
        public int IntervalShrink { get; }

        /// <summary><c>waveSync</c>.</summary>
        public int WaveSync { get; }

        /// <summary><c>finaleAt</c>.</summary>
        public int FinaleAt { get; }

        /// <summary><c>telegraphTime</c>.</summary>
        public int TelegraphTime { get; }

        /// <summary><c>maxWaveRatio</c>.</summary>
        public int MaxWaveRatio { get; }

        /// <summary><c>shamanJoins</c>.</summary>
        public int ShamanJoins { get; }

        /// <summary><c>maxAttackSpells</c>.</summary>
        public int MaxAttackSpells { get; }

        /// <summary><c>buffUse</c>.</summary>
        public int BuffUse { get; }

        /// <summary><c>modeFoot</c> (<c>ai.army.modes[pop.AttackMode.Foot]</c>).</summary>
        public int ModeFoot { get; }

        /// <summary><c>modeBoat</c>.</summary>
        public int ModeBoat { get; }

        /// <summary><c>modeBalloon</c>.</summary>
        public int ModeBalloon { get; }

        /// <summary><c>modeBridge</c>.</summary>
        public int ModeBridge { get; }

        /// <summary><c>modePass</c>.</summary>
        public int ModePass { get; }

        /// <summary><c>otherWays</c>.</summary>
        public int OtherWays { get; }

        /// <summary><c>otherWaysPeople</c>.</summary>
        public int OtherWaysPeople { get; }

        /// <summary><c>routePlanning</c>.</summary>
        public int RoutePlanning { get; }

        /// <summary><c>transitAvoid</c>.</summary>
        public int TransitAvoid { get; }

        /// <summary>The weight parameter of <paramref name="mode"/>.</summary>
        public int ModeWeight(Operations.AttackMode mode)
        {
            switch (mode)
            {
                case Operations.AttackMode.Boat:
                    return ModeBoat;
                case Operations.AttackMode.Balloon:
                    return ModeBalloon;
                case Operations.AttackMode.Bridge:
                    return ModeBridge;
                case Operations.AttackMode.Pass:
                    return ModePass;
                default:
                    return ModeFoot;
            }
        }
    }
}
