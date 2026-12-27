using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the operation managers' parameters (plan F15.5-6: base, economy, wood, scouting, construction, training, openings and defence), resolved once from the catalog.</summary>
    public sealed class AiOperationsParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiOperationsParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            MinRadius = catalog.Require("minRadius");
            MaxRadius = catalog.Require("maxRadius");
            DefenceMargin = catalog.Require("defenceMargin");
            HousingShare = catalog.Require("housingShare");
            HousedSoldiers = catalog.Require("housedSoldiers");
            FetchLost = catalog.Require("fetchLost");
            ConvertWild = catalog.Require("convertWild");
            ConvertRadius = catalog.Require("convertRadius");
            ConvertNeedRadius = catalog.Require("convertNeedRadius");
            ConvertEarly = catalog.Require("convertEarly");
            ConvertLossPercent = catalog.Require("convertLossPercent");
            Worship = catalog.Require("worship");
            WorshipRisk = catalog.Require("worshipRisk");
            VictorySite = catalog.Require("victorySite");
            IdleTolerance = catalog.Require("idleTolerance");
            EconomyPlanning = catalog.Require("economyPlanning");
            WoodRadius = catalog.Require("woodRadius");
            WoodRadiusMax = catalog.Require("woodRadiusMax");
            StockLow = catalog.Require("stockLow");
            StockHigh = catalog.Require("stockHigh");
            ReserveAbundant = catalog.Require("reserveAbundant");
            ReserveNormal = catalog.Require("reserveNormal");
            ReserveScarce = catalog.Require("reserveScarce");
            KeepPerTree = catalog.Require("keepPerTree");
            MaxGatherers = catalog.Require("maxGatherers");
            BatchTrips = catalog.Require("batchTrips");
            ScarceTrees = catalog.Require("scarceTrees");
            AbundantTrees = catalog.Require("abundantTrees");
            WoodPlanning = catalog.Require("woodPlanning");
            Scouts = catalog.Require("scouts");
            RecheckTicks = catalog.Require("recheckTicks");
            WatchChokepoints = catalog.Require("watchChokepoints");
            ScoutRisk = catalog.Require("scoutRisk");
            MaxSitesAtOnce = catalog.Require("maxSitesAtOnce");
            BuildersPerSite = catalog.Require("buildersPerSite");
            DoorLane = catalog.Require("doorLane");
            BuildAtSite = catalog.Require("buildAtSite");
            SiteBuildCells = catalog.Require("siteBuildCells");
            WatchTower = catalog.Require("watchTower");
            UsageRings = catalog.Require("usageRings");
            ExpandBig = catalog.Require("expandBig");
            StuckTicks = catalog.Require("stuckTicks");
            BadSpotTicks = catalog.Require("badSpotTicks");
            HutMargin = catalog.Require("hutMargin");
            MaxHuts = catalog.Require("maxHuts");
            MaxOutposts = catalog.Require("maxOutposts");
            OutpostsAtOnce = catalog.Require("outpostsAtOnce");
            HutLandCells = catalog.Require("hutLandCells");
            ExpansionThreat = catalog.Require("expansionThreat");
            TrainingAfterHuts = catalog.Require("trainingAfterHuts");
            MainTower = catalog.Require("mainTower");
            RepairBuilders = catalog.Require("repairBuilders");
            SoldierShare = catalog.Require("soldierShare");
            CalmTrainingHuts = catalog.Require("calmTrainingHuts");
            WorshipOnlyNew = catalog.Require("worshipOnlyNew");
            CalmSoldierShare = catalog.Require("calmSoldierShare");
            MinBraves = catalog.Require("minBraves");
            MaxTrainAtOnce = catalog.Require("maxTrainAtOnce");
            OpeningMaxTicks = catalog.Require("openingMaxTicks");
            OpeningPlanning = catalog.Require("openingPlanning");
            OpeningStyle = catalog.Require("openingStyle");
            CloseEnemyCells = catalog.Require("closeEnemyCells");
            MaxDefences = catalog.Require("maxDefences");
            SafetyFactor = catalog.Require("safetyFactor");
            CallToArmsAt = catalog.Require("callToArmsAt");
            PursueCells = catalog.Require("pursueCells");
            MaxWarnings = catalog.Require("maxWarnings");
            DefendAreaCells = catalog.Require("defendAreaCells");
            PreacherReachCells = catalog.Require("preacherReachCells");
            PreachersDefend = catalog.Require("preachersDefend");
            GuardsPerPoint = catalog.Require("guardsPerPoint");
            PostFireShare = catalog.Require("postFireShare");
            Patrols = catalog.Require("patrols");
            SettlementGuards = catalog.Require("settlementGuards");
            TowerSites = catalog.Require("towerSites");
            PostShareMax = catalog.Require("postShareMax");
            RemakeDelay = catalog.Require("remakeDelay");
        }

        /// <summary><c>minRadius</c>.</summary>
        public int MinRadius { get; }

        /// <summary><c>maxRadius</c>.</summary>
        public int MaxRadius { get; }

        /// <summary><c>defenceMargin</c>.</summary>
        public int DefenceMargin { get; }

        /// <summary><c>housingShare</c>.</summary>
        public int HousingShare { get; }

        /// <summary><c>housedSoldiers</c> (<see cref="Operations.HousedSoldiers"/>).</summary>
        public int HousedSoldiers { get; }

        /// <summary><c>fetchLost</c>.</summary>
        public int FetchLost { get; }

        /// <summary><c>convertWild</c>.</summary>
        public int ConvertWild { get; }

        /// <summary><c>convertRadius</c>.</summary>
        public int ConvertRadius { get; }

        /// <summary><c>convertNeedRadius</c>.</summary>
        public int ConvertNeedRadius { get; }

        /// <summary><c>convertEarly</c>.</summary>
        public int ConvertEarly { get; }

        /// <summary><c>convertLossPercent</c>.</summary>
        public int ConvertLossPercent { get; }

        /// <summary><c>worship</c>.</summary>
        public int Worship { get; }

        /// <summary><c>worshipRisk</c>.</summary>
        public int WorshipRisk { get; }

        /// <summary><c>victorySite</c> (plan F19.6 §9.4).</summary>
        public int VictorySite { get; }

        /// <summary><c>idleTolerance</c>.</summary>
        public int IdleTolerance { get; }

        /// <summary><c>economyPlanning</c>.</summary>
        public int EconomyPlanning { get; }

        /// <summary><c>woodRadius</c>.</summary>
        public int WoodRadius { get; }

        /// <summary><c>woodRadiusMax</c>.</summary>
        public int WoodRadiusMax { get; }

        /// <summary><c>stockLow</c>.</summary>
        public int StockLow { get; }

        /// <summary><c>stockHigh</c>.</summary>
        public int StockHigh { get; }

        /// <summary><c>reserveAbundant</c>.</summary>
        public int ReserveAbundant { get; }

        /// <summary><c>reserveNormal</c>.</summary>
        public int ReserveNormal { get; }

        /// <summary><c>reserveScarce</c>.</summary>
        public int ReserveScarce { get; }

        /// <summary><c>keepPerTree</c>.</summary>
        public int KeepPerTree { get; }

        /// <summary><c>maxGatherers</c>.</summary>
        public int MaxGatherers { get; }

        /// <summary><c>batchTrips</c>.</summary>
        public int BatchTrips { get; }

        /// <summary><c>scarceTrees</c>.</summary>
        public int ScarceTrees { get; }

        /// <summary><c>abundantTrees</c>.</summary>
        public int AbundantTrees { get; }

        /// <summary><c>woodPlanning</c>.</summary>
        public int WoodPlanning { get; }

        /// <summary><c>scouts</c>.</summary>
        public int Scouts { get; }

        /// <summary><c>recheckTicks</c>.</summary>
        public int RecheckTicks { get; }

        /// <summary><c>watchChokepoints</c>.</summary>
        public int WatchChokepoints { get; }

        /// <summary><c>scoutRisk</c>.</summary>
        public int ScoutRisk { get; }

        /// <summary><c>maxSitesAtOnce</c>.</summary>
        public int MaxSitesAtOnce { get; }

        /// <summary><c>buildersPerSite</c>.</summary>
        public int BuildersPerSite { get; }

        /// <summary><c>doorLane</c>.</summary>
        public int DoorLane { get; }

        /// <summary><c>buildAtSite</c>.</summary>
        public int BuildAtSite { get; }

        /// <summary><c>siteBuildCells</c>.</summary>
        public int SiteBuildCells { get; }

        /// <summary><c>watchTower</c>.</summary>
        public int WatchTower { get; }

        /// <summary><c>usageRings</c>.</summary>
        public int UsageRings { get; }

        /// <summary><c>expandBig</c>.</summary>
        public int ExpandBig { get; }

        /// <summary><c>stuckTicks</c>.</summary>
        public int StuckTicks { get; }

        /// <summary><c>badSpotTicks</c>.</summary>
        public int BadSpotTicks { get; }

        /// <summary><c>hutMargin</c>.</summary>
        public int HutMargin { get; }

        /// <summary><c>maxHuts</c>.</summary>
        public int MaxHuts { get; }

        /// <summary><c>maxOutposts</c>.</summary>
        public int MaxOutposts { get; }

        /// <summary><c>outpostsAtOnce</c>.</summary>
        public int OutpostsAtOnce { get; }

        /// <summary><c>hutLandCells</c>.</summary>
        public int HutLandCells { get; }

        /// <summary><c>expansionThreat</c>.</summary>
        public int ExpansionThreat { get; }

        /// <summary><c>trainingAfterHuts</c>.</summary>
        public int TrainingAfterHuts { get; }

        /// <summary><c>mainTower</c>.</summary>
        public int MainTower { get; }

        /// <summary><c>repairBuilders</c>.</summary>
        public int RepairBuilders { get; }

        /// <summary><c>soldierShare</c>.</summary>
        public int SoldierShare { get; }

        /// <summary>Huts before the first training building while no enemy has come at the tribe (0 = off).</summary>
        public int CalmTrainingHuts { get; }

        /// <summary><c>worshipOnlyNew</c>: worship only for a spell or building the tribe cannot get otherwise.</summary>
        public int WorshipOnlyNew { get; }

        /// <summary><c>calmSoldierShare</c>: soldier share while growing first.</summary>
        public int CalmSoldierShare { get; }

        /// <summary><c>minBraves</c>.</summary>
        public int MinBraves { get; }

        /// <summary><c>maxTrainAtOnce</c>.</summary>
        public int MaxTrainAtOnce { get; }

        /// <summary><c>openingMaxTicks</c>.</summary>
        public int OpeningMaxTicks { get; }

        /// <summary><c>openingPlanning</c>.</summary>
        public int OpeningPlanning { get; }

        /// <summary><c>openingStyle</c>.</summary>
        public int OpeningStyle { get; }

        /// <summary><c>closeEnemyCells</c>.</summary>
        public int CloseEnemyCells { get; }

        /// <summary><c>maxDefences</c>.</summary>
        public int MaxDefences { get; }

        /// <summary><c>safetyFactor</c>.</summary>
        public int SafetyFactor { get; }

        /// <summary><c>callToArmsAt</c>.</summary>
        public int CallToArmsAt { get; }

        /// <summary><c>maxWarnings</c>.</summary>
        public int MaxWarnings { get; }

        /// <summary><c>pursueCells</c>.</summary>
        public int PursueCells { get; }

        /// <summary><c>preacherReachCells</c>.</summary>
        public int PreacherReachCells { get; }

        /// <summary><c>defendAreaCells</c>.</summary>
        public int DefendAreaCells { get; }

        /// <summary><c>preachersDefend</c>.</summary>
        public int PreachersDefend { get; }

        /// <summary><c>guardsPerPoint</c>.</summary>
        public int GuardsPerPoint { get; }

        /// <summary><c>postFireShare</c>.</summary>
        public int PostFireShare { get; }

        /// <summary><c>patrols</c>.</summary>
        public int Patrols { get; }

        /// <summary><c>settlementGuards</c>.</summary>
        public int SettlementGuards { get; }

        /// <summary><c>towerSites</c>.</summary>
        public int TowerSites { get; }

        /// <summary><c>postShareMax</c>.</summary>
        public int PostShareMax { get; }

        /// <summary><c>remakeDelay</c>.</summary>
        public int RemakeDelay { get; }
    }
}
