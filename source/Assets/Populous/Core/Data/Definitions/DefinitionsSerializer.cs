using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Core.Spatial;
using Populous.Data.Content;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// <see cref="GameDefinitions"/> â‡„ BinJson2 DOM â‡„ indented JSON (the source in the repository) or the binary
    /// <c>.bjson</c> container (what the game loads). Format "populous.definitions", version 2, kind "PDEF". Both encodings
    /// hold the same DOM. Field names are camelCase; roles are lower-case words. Version 2 (F5) adds the rules
    /// <c>peoplePerTribeCap</c> and <c>buildingsPerTribeCap</c>; a version 1 file reads with the original's caps. Version 3
    /// (F6) adds the selection rules <c>commandGroups</c> and <c>selectionBoxMaxSideUnits</c> (an older file reads with 10
    /// groups and the original's 20-cell box) and the optional unit flag <c>selectable</c> (true when absent). Version 4 (F7)
    /// adds the optional <c>navigation</c> object (layers and limits; the original's two layers when absent). Version 5 (F8)
    /// adds the optional unit field <c>idleActivity</c> (from the role when absent) and the optional <c>behaviour</c> object
    /// (order queues, search budget, wait / worship / wander / wild people; the original's numbers for any part or key left
    /// out), the optional scenery fields <c>roles</c>, <c>woodUnits</c>, <c>woodGrowth</c>, <c>dormantTurns</c> and unit fields
    /// <c>woodCarry</c>, <c>chopTurns</c> (from the id / role when absent). The optional unit field <c>populationWeight</c>
    /// comes from the role when absent. Version 6 (F9) adds <c>footprints</c>, the optional <c>economy</c> object (placement,
    /// huts, reincarnation; the original's numbers for any part or key left out) and the building fields of plan F9 D2 (wood in
    /// units); a version 5 building (wood in points, <c>capacity</c>, <c>spawnTime</c>) reads with a one-cell footprint and the
    /// hut roles when it houses people. Version 7 (F10) replaces the spell's <c>rechargeSeconds</c> with the full spell record
    /// (<c>optimalChargeSeconds</c>, slot, targeting, shots, impact effects, tags…) and adds the sections <c>effects</c>,
    /// <c>statuses</c>, <c>projectiles</c> and <c>deaths</c> (plan F10.1); a version 6 spell reads with slot 0 and no impact.
    /// The optional scenery fields <c>sinks</c>, <c>sinkRate</c> and <c>sinkDepth</c> come from the id when absent. Version 8
    /// (F11) moves the unit's <c>meleeDamage</c> into its optional <c>combat</c> object (every key optional: the role's
    /// original values) and adds the optional <c>behaviour.combat</c> rules; a version 7 unit keeps its top-level
    /// <c>meleeDamage</c>. Version 9 gives every tribe the same rules: <c>rules.manaAdjustPercent</c>,
    /// <c>vehicleRules.vehicleUse</c> and the training row's <c>mana</c> replace the human/computer pairs, and
    /// <c>spellRules.humanCharges</c> / <c>computerCharges</c> and <c>behaviour.wood.computerRegrowPercent</c> are gone; an
    /// older file keeps the human value. Version 10 (F15.3) adds the optional <c>ai</c> block of units, buildings, spells and
    /// vehicles (<see cref="AiTraits"/>).
    /// </summary>
    public static partial class DefinitionsSerializer
    {
        /// <summary>Format name in the header.</summary>
        public const string FormatName = "populous.definitions";

        /// <summary>Layout version written by this build.</summary>
        public const int CurrentVersion = 10;

        /// <summary>FourCC of the <c>.bjson</c> container.</summary>
        public static readonly BJFourCC BinaryKind = new BJFourCC("PDEF");

        private static readonly string[] RootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "timeBase", "rules", "navigation", "movementProfiles", "vehicles", "vehicleMotion", "arrival", "avoidance", "behaviour", "units", "buildings", "spells", "scenery",
            "footprints", "economy", "effects", "statuses", "projectiles", "deaths", "spellRules", "vehicleRules", "armageddon",
        };

        private static readonly string[] NavigationKeys =
        {
            "layers", "approachRadiusNodes", "pathMargin", "shorePointsPerEdge", "searchesPerTick", "expansionsPerTick", "maxExpansionsPerSearch",
            "maxWaypoints", "shareStartRadiusCells", "failedCacheEntries", "failedCacheSeconds", "refineAheadLegs",
        };
        private static readonly string[] NavLayerKeys = { "id", "medium", "minClearance", "respectsNoAccess", "slopeCost" };
        private static readonly string[] SlopeCostKeys = { "lookAhead", "maxDrop", "divisor", "maxFactor" };
        private static readonly string[] MediumNames = { "land", "water" };

        private static readonly string[] RuleKeys =
        {
            "startMana", "maxMana", "manaAdjustPercent", "walkableHeightStep", "buildableHeightStep",
            "altitudeRangeBonusPercent", "peoplePerTribeCap", "buildingsPerTribeCap", "commandGroups", "selectionBoxMaxSideUnits",
        };

        private static readonly string[] UnitKeys = { "id", "role", "life", "speed", "manaPerUpdate", "selectable", "movement", "arrival", "idleActivity", "woodCarry", "chopTurns", "body", "populationWeight", "combat", "ai" };
        private static readonly string[] UnitKeysV7 = { "id", "role", "life", "speed", "manaPerUpdate", "meleeDamage", "selectable", "movement", "arrival", "idleActivity", "woodCarry", "chopTurns", "body", "populationWeight" };
        private static readonly string[] ArrivalKeys = { "maxPerCell", "ringRadius", "searchRadiusCells", "relayoutTurns", "stopNear", "ownCellSearchRadiusCells", "faceCellCentre", "stopAtGoal" };
        private static readonly string[] BehaviourKeys = { "orders", "searchesPerTick", "wait", "worship", "wander", "wild", "wood", "sleepingUnits", "flee", "burning", "hunter", "launch", "drown", "combat", "preach", "spy", "scatter", "victory", "prison", "homecoming", "navFailed", "autoBuild" };
        private static readonly string[] IdleActionKeys = { "role", "turns", "needs", "weight" };
        private static readonly string[] OrderRuleKeys = { "maxQueued", "initialRecords", "waitWhenDone" };
        private static readonly string[] WaitWhenDoneKeys = { "move", "gather-wood", "drop-wood" };
        private static readonly string[] WaitWhenDoneNames = { "order-point", "where-it-stands" };
        private static readonly string[] AvoidanceKeys = { "enabled", "lookAheadTurns", "vesselWaitTurns", "bounceTurns", "maxGroupMembers", "rowColumns", "rowSpacing", "tooFarOut" };
        private static readonly string[] ProfileKeys =
        {
            "id", "domain", "layer", "height", "turnRate", "speedJitterPercent", "accelerates", "turnSlowdownAngle", "turnSlowdownDivisor",
            "accelerateNumerator", "brakeNumerator", "minMovingSpeed", "stopSpeed", "catchUpPercent", "groupPaceNumerator", "groupPlaceSlack",
            "maxHeightStep", "slope", "flight", "body", "push", "avoidance", "avoidanceRadius",
        };

        private static readonly string[] SlopeKeys = { "lookAhead", "maxDrop", "divisor", "minStep" };
        private static readonly string[] FlightKeys = { "cruiseHeight", "cruiseHeightOverStructures", "climbRate", "descentRate", "lookAheadSamples", "lookAheadStepPercent" };
        private static readonly string[] BodyKeys = { "moveFraction", "minMove", "bodyFraction", "minBody" };
        private static readonly string[] BodyAllowedKeys = { "moveFraction", "minMove", "bodyFraction", "minBody", "leads", "leanDivisor", "leanCap" };
        private static readonly string[] PushKeys =
        {
            "maxAcross", "maxVertical", "waterFriction", "landFriction", "airFriction", "spinScale", "spinRandom", "spinDecay", "landSpinDecay",
            "rollDivisor", "rollCap", "rollMinSpin",
        };

        // Keys a push part may have: PushKeys plus the optional ones, read on their own.
        private static readonly string[] PushAllowedKeys = WithKeys(PushKeys, "gravity");

        private static readonly string[] VehicleKeys =
        {
            "id", "movement", "speed", "arrival", "capacity", "life", "woodCost", "seats", "boardReach", "disembarkAhead", "disembarkRetryAhead",
            "cursor", "death", "wreckEffect", "ai",
        };
        private static readonly string[] VehicleMotionKeys =
        {
            "settleSpeed", "alignEveryTurns", "alignRate", "idleCheckTurns", "driftSpeed", "driftRange", "driftRetargetTurns",
            "driftRetargetFoundTurns", "driftReachUnits", "strandTiltRate", "standCheckTurns",
        };

        private static readonly string[] DomainNames = { "land", "sea", "air" };
        private static readonly string[] HeightNames = { "ground", "sea-surface", "flight" };
        private static readonly string[] AvoidanceNames = { "none", "walkers", "vessels", "flyers" };
        private static readonly string[] BuildingKeys =
        {
            "id", "woodCost", "maxBuilders", "flattenBuilders", "flattenStep", "workRadius", "startWoodUnits", "room", "housing", "sprogTurns",
            "sprogStartShort", "upgradeTo", "upgradeTurns", "damageLimit", "mapShadow", "height", "lookFootprints", "faces", "smokePoint", "attachOffsets", "settleStep", "explodeLimit", "canSink", "footprint", "roles", "info",
            "sprogUnit", "explodeEffect", "guardPoint", "trains", "makes", "exitAhead", "exitTurn", "exitLift", "workerLift", "channelEffect", "ai",
        };

        private static readonly string[] BuildingKeysV5 = { "id", "woodCost", "capacity", "spawnTime" };
        private static readonly string[] WaveKeys = { "move", "rebirth" };
        private static readonly string[] EconomyKeys = { "placement", "huts", "growthBands", "mana", "guard", "damage", "ground", "scorch", "reincarnation", "sites", "faces", "dismantle", "training", "visibility" };
        private static readonly string[] TrainingBandKeys = { "from", "percent" };
        private static readonly string[] TrainingManaKeys = { "unit", "mana" };
        private static readonly string[] ManaKeys = { "everyTurns", "rows" };
        private static readonly string[] ManaRowKeys = { "unit", "idle", "busy", "busyWhen" };

        /// <summary>Footprint id every version 5 building gets: one body cell.</summary>
        public const string V5FootprintId = "single-cell";
        private static readonly string[] SceneryKeys = { "id", "wood", "roles", "woodUnits", "woodGrowth", "dormantTurns", "mapShadow", "height", "faces", "sinks", "sinkRate", "sinkDepth", "worship" };

        /// <summary>The DOM of a definitions set (the same for both encodings).</summary>
        public static BJObject ToDom(GameDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            BJObject root = ContentDocument.NewRoot(FormatName, CurrentVersion);
            root.Add("timeBase", definitions.TimeBase.UnitsPerSecond);

            GameRules rules = definitions.Rules;
            var rulesDom = new BJObject();
            rulesDom.Add("startMana", rules.StartMana);
            rulesDom.Add("maxMana", rules.MaxMana);
            rulesDom.Add("manaAdjustPercent", rules.ManaAdjustPercent);
            rulesDom.Add("walkableHeightStep", rules.WalkableHeightStep);
            rulesDom.Add("buildableHeightStep", rules.BuildableHeightStep);
            var bonus = new BJArray(rules.AltitudeRangeBonusPercent.Count);
            for (int i = 0; i < rules.AltitudeRangeBonusPercent.Count; i++)
            {
                bonus.Add(rules.AltitudeRangeBonusPercent[i]);
            }

            rulesDom.Add("altitudeRangeBonusPercent", bonus);
            rulesDom.Add("peoplePerTribeCap", rules.PeoplePerTribeCap);
            rulesDom.Add("buildingsPerTribeCap", rules.BuildingsPerTribeCap);
            rulesDom.Add("commandGroups", rules.CommandGroups);
            rulesDom.Add("selectionBoxMaxSideUnits", rules.SelectionBoxMaxSideUnits);
            root.Add("rules", rulesDom);
            root.Add("navigation", NavigationToDom(definitions.Navigation));
            var profiles = new BJArray(definitions.MovementProfiles.Count);
            foreach (MovementProfile profile in definitions.MovementProfiles)
            {
                profiles.Add(ProfileToDom(profile));
            }

            root.Add("movementProfiles", profiles);
            var vehicles = new BJArray(definitions.Vehicles.Count);
            foreach (VehicleDefinition vehicle in definitions.Vehicles)
            {
                var dom = new BJObject();
                dom.Add("id", vehicle.Id);
                dom.Add("movement", vehicle.Movement);
                dom.Add("speed", vehicle.Speed);
                dom.Add("arrival", vehicle.Arrival);
                dom.Add("capacity", vehicle.Capacity);
                dom.Add("life", vehicle.Life);
                dom.Add("woodCost", vehicle.WoodCost);
                var seats = new BJArray(vehicle.Seats.Count);
                foreach (VehicleSeat seat in vehicle.Seats)
                {
                    var seatDom = new BJArray(3);
                    seatDom.Add((int)seat.Side);
                    seatDom.Add((int)seat.Forward);
                    seatDom.Add((int)seat.Up);
                    seats.Add(seatDom);
                }

                dom.Add("seats", seats);
                dom.Add("boardReach", vehicle.BoardReach);
                dom.Add("disembarkAhead", vehicle.DisembarkAhead);
                dom.Add("disembarkRetryAhead", vehicle.DisembarkRetryAhead);
                if (vehicle.Cursor != null)
                {
                    dom.Add("cursor", vehicle.Cursor);
                }

                dom.Add("death", vehicle.Death);
                if (vehicle.WreckEffect != null)
                {
                    dom.Add("wreckEffect", vehicle.WreckEffect);
                }

                vehicles.Add(dom);
            }

            root.Add("vehicles", vehicles);
            root.Add("vehicleRules", RuleSetToDom(definitions.VehicleRules));
            VehicleMotionRules motion = definitions.VehicleMotion;
            root.Add("vehicleMotion", IntsToDom(VehicleMotionKeys, motion.SettleSpeed, motion.AlignEveryTurns, motion.AlignRate,
                motion.IdleCheckTurns, motion.DriftSpeed, motion.DriftRange, motion.DriftRetargetTurns, motion.DriftRetargetFoundTurns,
                motion.DriftReachUnits, motion.StrandTiltRate, motion.StandCheckTurns));
            ArrivalRules arrival = definitions.Arrival;
            var arrivalDom = new BJObject();
            arrivalDom.Add("maxPerCell", arrival.MaxPerCell);
            var ring = new BJArray(arrival.RingRadiusByCount.Count);
            foreach (int radius in arrival.RingRadiusByCount)
            {
                ring.Add(radius);
            }

            arrivalDom.Add("ringRadius", ring);
            arrivalDom.Add("searchRadiusCells", arrival.SearchRadiusCells);
            arrivalDom.Add("relayoutTurns", arrival.RelayoutTurns);
            arrivalDom.Add("stopNear", arrival.StopNearUnits);
            arrivalDom.Add("ownCellSearchRadiusCells", arrival.OwnCellSearchRadiusCells);
            arrivalDom.Add("faceCellCentre", arrival.FaceCellCentre);
            arrivalDom.Add("stopAtGoal", arrival.StopAtGoalUnits);
            root.Add("arrival", arrivalDom);
            AvoidanceRules avoidance = definitions.Avoidance;
            var avoidanceDom = new BJObject();
            avoidanceDom.Add("enabled", avoidance.Enabled);
            avoidanceDom.Add("lookAheadTurns", avoidance.LookAheadTurns);
            avoidanceDom.Add("vesselWaitTurns", avoidance.VesselWaitTurns);
            avoidanceDom.Add("bounceTurns", avoidance.BounceTurns);
            avoidanceDom.Add("maxGroupMembers", avoidance.MaxGroupMembers);
            avoidanceDom.Add("rowColumns", avoidance.RowColumns);
            avoidanceDom.Add("rowSpacing", avoidance.RowSpacing);
            avoidanceDom.Add("tooFarOut", avoidance.TooFarOut);
            root.Add("avoidance", avoidanceDom);

            OrderRules orders = definitions.Behaviour.Orders;
            var waitsDom = new BJObject();
            waitsDom.Add("move", WaitWhenDoneNames[(int)orders.MoveWaits]);
            waitsDom.Add("gather-wood", WaitWhenDoneNames[(int)orders.GatherWoodWaits]);
            waitsDom.Add("drop-wood", WaitWhenDoneNames[(int)orders.DropWoodWaits]);
            var ordersDom = new BJObject();
            ordersDom.Add("maxQueued", orders.MaxQueued);
            ordersDom.Add("initialRecords", orders.InitialRecords);
            ordersDom.Add("waitWhenDone", waitsDom);
            var behaviourDom = new BJObject();
            behaviourDom.Add("orders", ordersDom);
            behaviourDom.Add("searchesPerTick", definitions.Behaviour.SearchesPerTick);
            BJObject waitDom = RuleSetToDom(definitions.Behaviour.Wait);
            var actionsDom = new BJArray(definitions.Behaviour.Wait.IdleActions.Count);
            foreach (IdleActionDefinition action in definitions.Behaviour.Wait.IdleActions)
            {
                var actionDom = new BJObject();
                actionDom.Add("role", RoleName(action.Role));
                actionDom.Add("turns", action.Turns);
                actionDom.Add("needs", action.AloneInCell ? "alone-in-cell" : "nothing");
                actionDom.Add("weight", action.Weight);
                actionsDom.Add(actionDom);
            }

            waitDom.Add("idleActions", actionsDom);
            behaviourDom.Add("wait", waitDom);
            behaviourDom.Add("worship", RuleSetToDom(definitions.Behaviour.Worship));
            behaviourDom.Add("wander", RuleSetToDom(definitions.Behaviour.Wander));
            behaviourDom.Add("wild", RuleSetToDom(definitions.Behaviour.Wild));
            behaviourDom.Add("wood", RuleSetToDom(definitions.Behaviour.Wood));
            behaviourDom.Add("sleepingUnits", definitions.Behaviour.SleepingUnits);
            behaviourDom.Add("flee", RuleSetToDom(definitions.Behaviour.Flee));
            behaviourDom.Add("burning", RuleSetToDom(definitions.Behaviour.Burning));
            behaviourDom.Add("hunter", RuleSetToDom(definitions.Behaviour.Hunter));
            behaviourDom.Add("launch", RuleSetToDom(definitions.Behaviour.Launch));
            behaviourDom.Add("drown", RuleSetToDom(definitions.Behaviour.Drown));
            behaviourDom.Add("combat", RuleSetToDom(definitions.Behaviour.Combat));
            behaviourDom.Add("preach", RuleSetToDom(definitions.Behaviour.Preach));
            behaviourDom.Add("spy", RuleSetToDom(definitions.Behaviour.Spy));
            behaviourDom.Add("scatter", RuleSetToDom(definitions.Behaviour.Scatter));
            behaviourDom.Add("victory", RuleSetToDom(definitions.Behaviour.Victory));
            behaviourDom.Add("prison", RuleSetToDom(definitions.Behaviour.Prison));
            behaviourDom.Add("homecoming", RuleSetToDom(definitions.Behaviour.Homecoming));
            behaviourDom.Add("navFailed", RuleSetToDom(definitions.Behaviour.NavFailed));
            behaviourDom.Add("autoBuild", RuleSetToDom(definitions.Behaviour.AutoBuild));
            root.Add("behaviour", behaviourDom);

            var units = new BJArray(definitions.Units.Count);
            for (int i = 0; i < definitions.Units.Count; i++)
            {
                UnitDefinition unit = definitions.Units[i];
                var dom = new BJObject();
                dom.Add("id", unit.Id);
                dom.Add("role", RoleName(unit.Role));
                dom.Add("life", unit.Life);
                dom.Add("speed", unit.Speed);
                dom.Add("manaPerUpdate", unit.ManaPerUpdate);
                dom.Add("selectable", unit.Selectable);
                dom.Add("movement", unit.Movement);
                dom.Add("arrival", ArrivalNames.NameOf(unit.Arrival));
                dom.Add("idleActivity", unit.IdleActivity);
                dom.Add("woodCarry", unit.WoodCarry);
                dom.Add("chopTurns", unit.ChopTurns);
                dom.Add("populationWeight", unit.PopulationWeight);
                if (unit.Body != null)
                {
                    dom.Add("body", BodyToDom(unit.Body));
                }

                dom.Add("combat", CombatToDom(unit.Combat));
                units.Add(dom);
            }

            root.Add("units", units);

            var buildings = new BJArray(definitions.Buildings.Count);
            for (int i = 0; i < definitions.Buildings.Count; i++)
            {
                buildings.Add(BuildingToDom(definitions.Buildings[i]));
            }

            root.Add("buildings", buildings);

            var spells = new BJArray(definitions.Spells.Count);
            for (int i = 0; i < definitions.Spells.Count; i++)
            {
                spells.Add(BJValue.FromObject(SpellToDom(definitions.Spells[i])));
            }

            root.Add("spells", spells);

            var scenery = new BJArray(definitions.Scenery.Count);
            for (int i = 0; i < definitions.Scenery.Count; i++)
            {
                SceneryDefinition item = definitions.Scenery[i];
                var dom = new BJObject();
                dom.Add("id", item.Id);
                dom.Add("wood", item.Wood);
                var roles = new BJArray(4);
                foreach (string role in SceneryDefinition.RoleNamesOf(item.Roles))
                {
                    roles.Add(role);
                }

                dom.Add("roles", roles);
                dom.Add("woodUnits", item.WoodUnits);
                dom.Add("woodGrowth", item.WoodGrowth);
                dom.Add("dormantTurns", item.DormantTurns);
                dom.Add("mapShadow", item.MapShadow);
                if (item.Height > 0)
                {
                    dom.Add("height", item.Height);
                }

                if (item.Faces != null)
                {
                    dom.Add("faces", item.Faces.ToString());
                }

                dom.Add("sinks", item.Sinks);
                dom.Add("sinkRate", item.SinkRate);
                dom.Add("sinkDepth", item.SinkDepth);
                if (item.Worship != null)
                {
                    dom.Add("worship", RuleSetToDom(item.Worship));
                }

                scenery.Add(dom);
            }

            root.Add("scenery", scenery);
            var footprints = new BJArray(definitions.Footprints.Count);
            foreach (FootprintDefinition footprint in definitions.Footprints)
            {
                footprints.Add(FootprintDom.ToDom(footprint));
            }

            root.Add("footprints", footprints);
            root.Add("economy", EconomyToDom(definitions.Economy));
            AddPieceSections(root, definitions);
            AiToDom(root, definitions.Ai);
            return root;
        }

        /// <summary>Reads definitions from their DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static GameDefinitions FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            int version = ContentDocument.ReadVersion(root, FormatName, CurrentVersion);
            root = Upgraded(root, version);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            var timeBase = new TimeBase(DomFields.RequiredInt(root, "timeBase", string.Empty, 1, 1000));

            BJObject rulesDom = DomFields.RequiredObject(root, "rules", string.Empty);
            DomFields.CheckKeys(rulesDom, "rules", trust, RuleKeys);
            BJArray bonusDom = DomFields.RequiredArray(rulesDom, "altitudeRangeBonusPercent", "rules");
            var bonus = new int[bonusDom.Count];
            for (int i = 0; i < bonus.Length; i++)
            {
                bonus[i] = DomFields.AsInt(bonusDom[i], DomFields.Index("rules.altitudeRangeBonusPercent", i));
            }

            GameRules rules = Wrap("rules", () => new GameRules(
                Int(rulesDom, "startMana", "rules"),
                Int(rulesDom, "maxMana", "rules"),
                Int(rulesDom, "manaAdjustPercent", "rules"),
                Int(rulesDom, "walkableHeightStep", "rules"),
                Int(rulesDom, "buildableHeightStep", "rules"),
                bonus,
                Cap(rulesDom, "peoplePerTribeCap", version, GameRules.DefaultPeoplePerTribeCap),
                Cap(rulesDom, "buildingsPerTribeCap", version, GameRules.DefaultBuildingsPerTribeCap),
                FromVersion(rulesDom, "commandGroups", version, 3, GameRules.DefaultCommandGroups, 1, GameRules.MaxCommandGroups),
                FromVersion(rulesDom, "selectionBoxMaxSideUnits", version, 3, GameRules.DefaultSelectionBoxMaxSideUnits, 0, int.MaxValue)));

            BJObject navigationDom = DomFields.OptionalObject(root, "navigation", string.Empty);
            NavigationRules navigation = navigationDom == null ? NavigationRules.Default : NavigationFromDom(navigationDom, trust);

            UnitDefinition[] units = ReadList(root, "units", trust, version >= 8 ? UnitKeys : UnitKeysV7, u => u.Id, (dom, path) => new UnitDefinition(
                DomFields.RequiredString(dom, "id", path),
                ParseRole(DomFields.RequiredString(dom, "role", path), DomFields.Path(path, "role")),
                Int(dom, "life", path),
                Int(dom, "speed", path),
                Int(dom, "manaPerUpdate", path),
                version >= 8 ? 0 : Int(dom, "meleeDamage", path),
                DomFields.OptionalBool(dom, "selectable", path, true),
                DomFields.OptionalString(dom, "movement", path, null),
                DomFields.OptionalString(dom, "arrival", path, null),
                DomFields.OptionalString(dom, "idleActivity", path, null),
                OptionalCount(dom, "woodCarry", path),
                OptionalCount(dom, "chopTurns", path),
                BodyFromDom(DomFields.OptionalObject(dom, "body", path), DomFields.Path(path, "body"), trust),
                OptionalCount(dom, "populationWeight", path),
                version >= 8 ? CombatFromDom(dom, path, trust) : null));

            BuildingDefinition[] buildings = version >= 6
                ? ReadList(root, "buildings", trust, BuildingKeys, b => b.Id, BuildingFromDom)
                : ReadList(root, "buildings", trust, BuildingKeysV5, b => b.Id, BuildingFromV5Dom);
            FootprintDefinition[] footprints = version >= 6
                ? ReadList(root, "footprints", trust, null, f => f.Id, (dom, path) => FootprintDom.FromDom(dom, path, trust))
                : new[] { V5Footprint() };
            EconomyRules economy = EconomyFromDom(DomFields.OptionalObject(root, "economy", string.Empty), trust);

            SpellDefinition[] spells = ReadList(root, "spells", trust, version >= 7 ? SpellKeys : SpellKeysV6, sp => sp.Id,
                (dom, path) => SpellFromDom(dom, path, version));
            EffectDefinition[] effects = ReadList(root, "effects", trust, EffectKeys, e => e.Id, (dom, path) => EffectFromDom(dom, path, trust));
            StatusDefinition[] statuses = ReadList(root, "statuses", trust, StatusKeys, e => e.Id, (dom, path) => StatusFromDom(dom, path, trust));
            ProjectileDefinition[] projectiles = ReadList(root, "projectiles", trust, ProjectileKeys, e => e.Id, ProjectileFromDom);
            DeathDefinition[] deaths = ReadList(root, "deaths", trust, DeathKeys, e => e.Id, DeathFromDom);

            SceneryDefinition[] scenery = ReadList(root, "scenery", trust, SceneryKeys, sc => sc.Id, (dom, path) => new SceneryDefinition(
                DomFields.RequiredString(dom, "id", path),
                Int(dom, "wood", path),
                SceneryRolesFromDom(dom, path),
                OptionalCount(dom, "woodUnits", path),
                OptionalCount(dom, "woodGrowth", path),
                OptionalCount(dom, "dormantTurns", path),
                OptionalCount(dom, "mapShadow", path),
                SceneryFaces(dom, path),
                dom.ContainsKey("sinks") ? DomFields.OptionalBool(dom, "sinks", path, false) : (bool?)null,
                OptionalCount(dom, "sinkRate", path),
                OptionalCount(dom, "sinkDepth", path),
                WorshipSiteFromDom(dom, path, trust),
                OptionalCount(dom, "height", path)));

            MovementProfile[] profiles = DomFields.OptionalArray(root, "movementProfiles", string.Empty) == null
                ? null
                : ReadList(root, "movementProfiles", trust, ProfileKeys, p => p.Id, (dom, path) => ProfileFromDom(dom, path, trust));
            VehicleDefinition[] vehicles = DomFields.OptionalArray(root, "vehicles", string.Empty) == null
                ? null
                : ReadList(root, "vehicles", trust, VehicleKeys, v => v.Id, (dom, path) => new VehicleDefinition(
                    DomFields.RequiredString(dom, "id", path),
                    DomFields.RequiredString(dom, "movement", path),
                    Int(dom, "speed", path),
                    DomFields.OptionalString(dom, "arrival", path, null),
                    Int(dom, "capacity", path),
                    Int(dom, "life", path),
                    DomFields.OptionalInt(dom, "woodCost", path, 0, 0, int.MaxValue),
                    SeatsFromDom(dom, path),
                    DomFields.OptionalInt(dom, "boardReach", path, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(dom, "disembarkAhead", path, 512, 0, int.MaxValue),
                    DomFields.OptionalInt(dom, "disembarkRetryAhead", path, 768, 0, int.MaxValue),
                    DomFields.OptionalString(dom, "cursor", path, null),
                    DomFields.OptionalString(dom, "death", path, null),
                    DomFields.OptionalString(dom, "wreckEffect", path, null)));
            BJObject motionDom = DomFields.OptionalObject(root, "vehicleMotion", string.Empty);
            VehicleMotionRules motion = null;
            if (motionDom != null)
            {
                DomFields.CheckKeys(motionDom, "vehicleMotion", trust, VehicleMotionKeys);
                int[] v = IntsFromDom(motionDom, "vehicleMotion", VehicleMotionKeys);
                motion = Wrap("vehicleMotion", () => new VehicleMotionRules(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10]));
            }

            ArrivalRules arrival = null;
            BJObject arrivalDom = DomFields.OptionalObject(root, "arrival", string.Empty);
            if (arrivalDom != null)
            {
                DomFields.CheckKeys(arrivalDom, "arrival", trust, ArrivalKeys);
                BJArray ringDom = DomFields.RequiredArray(arrivalDom, "ringRadius", "arrival");
                var ring = new int[ringDom.Count];
                for (int i = 0; i < ring.Length; i++)
                {
                    ring[i] = DomFields.AsInt(ringDom[i], DomFields.Index("arrival.ringRadius", i));
                }

                arrival = Wrap("arrival", () => new ArrivalRules(Int(arrivalDom, "maxPerCell", "arrival"), ring, Int(arrivalDom, "searchRadiusCells", "arrival"),
                    Int(arrivalDom, "relayoutTurns", "arrival"), Int(arrivalDom, "stopNear", "arrival"), Int(arrivalDom, "ownCellSearchRadiusCells", "arrival"),
                    DomFields.OptionalBool(arrivalDom, "faceCellCentre", "arrival", true), Int(arrivalDom, "stopAtGoal", "arrival")));
            }

            AvoidanceRules avoidance = null;
            BJObject avoidanceDom = DomFields.OptionalObject(root, "avoidance", string.Empty);
            if (avoidanceDom != null)
            {
                DomFields.CheckKeys(avoidanceDom, "avoidance", trust, AvoidanceKeys);
                avoidance = Wrap("avoidance", () => new AvoidanceRules(DomFields.OptionalBool(avoidanceDom, "enabled", "avoidance", true),
                    Int(avoidanceDom, "lookAheadTurns", "avoidance"), Int(avoidanceDom, "vesselWaitTurns", "avoidance"), Int(avoidanceDom, "bounceTurns", "avoidance"),
                    Int(avoidanceDom, "maxGroupMembers", "avoidance"), Int(avoidanceDom, "rowColumns", "avoidance"), Int(avoidanceDom, "rowSpacing", "avoidance"),
                    Int(avoidanceDom, "tooFarOut", "avoidance")));
            }

            BehaviourRules behaviour = BehaviourFromDom(DomFields.OptionalObject(root, "behaviour", string.Empty), trust);
            return Wrap(string.Empty, () => new GameDefinitions(timeBase, rules, units, buildings, spells, scenery, navigation, profiles,
                vehicles, motion, arrival, avoidance, behaviour, footprints, economy, effects, statuses, projectiles, deaths,
                RuleSetFromDom(DomFields.OptionalObject(root, "spellRules", string.Empty), trust, SpellRules.Original, v => new SpellRules(v)),
                RuleSetFromDom(DomFields.OptionalObject(root, "vehicleRules", string.Empty), trust, VehicleRules.Original, v => new VehicleRules(v)),
                AiFromDom(root, trust),
                ArmageddonFromDom(DomFields.OptionalObject(root, "armageddon", string.Empty), trust)));
        }

        // A vehicle's seats (plan F12.1.1): [[side, forward, up], …] in boarding order; none when the key is absent.
        private static VehicleSeat[] SeatsFromDom(BJObject dom, string path)
        {
            BJArray list = DomFields.OptionalArray(dom, "seats", path);
            if (list == null)
            {
                return null;
            }

            string seatsPath = DomFields.Path(path, "seats");
            var seats = new VehicleSeat[list.Count];
            for (int i = 0; i < seats.Length; i++)
            {
                string itemPath = DomFields.Index(seatsPath, i);
                BJArray seat = DomFields.AsArray(list[i], itemPath);
                if (seat.Count != 3)
                {
                    throw new ContentFormatException(itemPath, "a seat is [side, forward, up]");
                }

                seats[i] = new VehicleSeat(
                    DomFields.InRange(DomFields.AsInt(seat[0], itemPath), short.MinValue, short.MaxValue, itemPath),
                    DomFields.InRange(DomFields.AsInt(seat[1], itemPath), short.MinValue, short.MaxValue, itemPath),
                    DomFields.InRange(DomFields.AsInt(seat[2], itemPath), short.MinValue, short.MaxValue, itemPath));
            }

            return seats;
        }

        private static BehaviourRules BehaviourFromDom(BJObject dom, ContentTrust trust)
        {
            if (dom == null)
            {
                return null;
            }

            DomFields.CheckKeys(dom, "behaviour", trust, BehaviourKeys);
            OrderRules orders = OrderRules.Original;
            BJObject ordersDom = DomFields.OptionalObject(dom, "orders", "behaviour");
            if (ordersDom != null)
            {
                DomFields.CheckKeys(ordersDom, "behaviour.orders", trust, OrderRuleKeys);
                WaitWhenDone move = OrderRules.Original.MoveWaits;
                WaitWhenDone gather = OrderRules.Original.GatherWoodWaits;
                WaitWhenDone drop = OrderRules.Original.DropWoodWaits;
                BJObject waitsDom = DomFields.OptionalObject(ordersDom, "waitWhenDone", "behaviour.orders");
                if (waitsDom != null)
                {
                    const string waitsPath = "behaviour.orders.waitWhenDone";
                    DomFields.CheckKeys(waitsDom, waitsPath, trust, WaitWhenDoneKeys);
                    move = ParseWaits(DomFields.OptionalString(waitsDom, "move", waitsPath, null), move, waitsPath);
                    gather = ParseWaits(DomFields.OptionalString(waitsDom, "gather-wood", waitsPath, null), gather, waitsPath);
                    drop = ParseWaits(DomFields.OptionalString(waitsDom, "drop-wood", waitsPath, null), drop, waitsPath);
                }

                int maxQueued = DomFields.OptionalInt(ordersDom, "maxQueued", "behaviour.orders", OrderRules.Original.MaxQueued, 1, OrderRules.MaxQueueLimit);
                int initialRecords = DomFields.OptionalInt(ordersDom, "initialRecords", "behaviour.orders", OrderRules.Original.InitialRecords, 1, 1 << 20);
                orders = Wrap("behaviour.orders", () => new OrderRules(maxQueued, initialRecords, move, gather, drop));
            }

            int searches = DomFields.OptionalInt(dom, "searchesPerTick", "behaviour", BehaviourRules.Original.SearchesPerTick, 0, 1 << 20);
            WaitRules wait = WaitFromDom(DomFields.OptionalObject(dom, "wait", "behaviour"), trust);
            WorshipRules worship = RuleSetFromDom(DomFields.OptionalObject(dom, "worship", "behaviour"), trust, WorshipRules.Original,
                v => new WorshipRules(v));
            WanderRules wander = RuleSetFromDom(DomFields.OptionalObject(dom, "wander", "behaviour"), trust, WanderRules.Original,
                v => new WanderRules(v));
            WildRules wild = RuleSetFromDom(DomFields.OptionalObject(dom, "wild", "behaviour"), trust, WildRules.Original, v => new WildRules(v));
            WoodRules wood = RuleSetFromDom(DomFields.OptionalObject(dom, "wood", "behaviour"), trust, WoodRules.Original, v => new WoodRules(v));
            bool sleeping = DomFields.OptionalBool(dom, "sleepingUnits", "behaviour", true);
            FleeRules flee = RuleSetFromDom(DomFields.OptionalObject(dom, "flee", "behaviour"), trust, FleeRules.Original, v => new FleeRules(v));
            BurningRules burning = RuleSetFromDom(DomFields.OptionalObject(dom, "burning", "behaviour"), trust, BurningRules.Original,
                v => new BurningRules(v));
            HunterRules hunter = RuleSetFromDom(DomFields.OptionalObject(dom, "hunter", "behaviour"), trust, HunterRules.Original,
                v => new HunterRules(v));
            LaunchRules launch = RuleSetFromDom(DomFields.OptionalObject(dom, "launch", "behaviour"), trust, LaunchRules.Default,
                v => new LaunchRules(v));
            DrownRules drown = RuleSetFromDom(DomFields.OptionalObject(dom, "drown", "behaviour"), trust, DrownRules.Original,
                v => new DrownRules(v));
            CombatRules combat = RuleSetFromDom(DomFields.OptionalObject(dom, "combat", "behaviour"), trust, CombatRules.Original,
                v => new CombatRules(v));
            PreachRules preach = RuleSetFromDom(DomFields.OptionalObject(dom, "preach", "behaviour"), trust, PreachRules.Original,
                v => new PreachRules(v));
            SpyRules spy = RuleSetFromDom(DomFields.OptionalObject(dom, "spy", "behaviour"), trust, SpyRules.Original, v => new SpyRules(v));
            ScatterRules scatter = RuleSetFromDom(DomFields.OptionalObject(dom, "scatter", "behaviour"), trust, ScatterRules.Original,
                v => new ScatterRules(v));
            VictoryRules victory = RuleSetFromDom(DomFields.OptionalObject(dom, "victory", "behaviour"), trust, VictoryRules.Original,
                v => new VictoryRules(v));
            PrisonRules prison = RuleSetFromDom(DomFields.OptionalObject(dom, "prison", "behaviour"), trust, PrisonRules.Original,
                v => new PrisonRules(v));
            HomecomingRules homecoming = RuleSetFromDom(DomFields.OptionalObject(dom, "homecoming", "behaviour"), trust, HomecomingRules.Original,
                v => new HomecomingRules(v));
            NavFailedRules navFailed = RuleSetFromDom(DomFields.OptionalObject(dom, "navFailed", "behaviour"), trust, NavFailedRules.Original,
                v => new NavFailedRules(v));
            AutoBuildRules autoBuild = RuleSetFromDom(DomFields.OptionalObject(dom, "autoBuild", "behaviour"), trust, AutoBuildRules.Original,
                v => new AutoBuildRules(v));
            return Wrap("behaviour", () => new BehaviourRules(orders, searches, wait, worship, wander, wild, wood, sleeping, flee, burning, hunter, launch,
                drown, combat, preach, spy, scatter, victory, prison, homecoming, navFailed, autoBuild));
        }

        private static readonly string[] CombatExtraKeys = { "flags", "shot" };

        // A unit's combat object: the int keys, its flag names and its shot.
        private static BJObject CombatToDom(UnitCombat combat)
        {
            BJObject dom = RuleSetToDom(combat);
            var flags = new BJArray(UnitCombat.FlagNames.Length);
            foreach (string name in UnitCombat.FlagNamesOf(combat.Flags))
            {
                flags.Add(name);
            }

            dom.Add("flags", flags);
            dom.Add("shot", combat.Shot ?? string.Empty); // always written: "" is no shot (missing keeps the role's)

            return dom;
        }

        // A version 8 unit's combat object: every key optional, the role's original values (with meleeDamage 0) for the missing ones.
        private static UnitCombat CombatFromDom(BJObject unitDom, string unitPath, ContentTrust trust)
        {
            UnitRole role = ParseRole(DomFields.RequiredString(unitDom, "role", unitPath), DomFields.Path(unitPath, "role"));
            UnitCombat original = UnitCombat.ForRole(role, 0);
            BJObject dom = DomFields.OptionalObject(unitDom, "combat", unitPath);
            if (dom == null)
            {
                return original;
            }

            string path = DomFields.Path(unitPath, "combat");
            var keys = new string[original.Keys.Count + CombatExtraKeys.Length];
            for (int i = 0; i < original.Keys.Count; i++)
            {
                keys[i] = original.Keys[i];
            }

            for (int i = 0; i < CombatExtraKeys.Length; i++)
            {
                keys[original.Keys.Count + i] = CombatExtraKeys[i];
            }

            DomFields.CheckKeys(dom, path, trust, keys);
            var values = new int[original.Keys.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.OptionalInt(dom, original.Keys[i], path, original.Values[i], 0, int.MaxValue);
            }

            CombatFlags flags = original.Flags;
            if (DomFields.OptionalArray(dom, "flags", path) != null)
            {
                BJArray list = DomFields.RequiredArray(dom, "flags", path);
                flags = CombatFlags.None;
                for (int i = 0; i < list.Count; i++)
                {
                    string itemPath = DomFields.Index(DomFields.Path(path, "flags"), i);
                    string name = DomFields.AsString(list[i], itemPath);
                    if (!UnitCombat.TryParseFlag(name, out CombatFlags flag))
                    {
                        throw new ContentFormatException(itemPath, "unknown combat flag \"" + name + "\"");
                    }

                    flags |= flag;
                }
            }

            string shot = dom.ContainsKey("shot") ? DomFields.RequiredString(dom, "shot", path) : original.Shot; // "" → none
            return Wrap(path, () => new UnitCombat(values, flags, shot));
        }

        private static int? OptionalCount(BJObject dom, string key, string path)
        {
            if (!dom.ContainsKey(key))
            {
                return null;
            }

            return DomFields.RequiredInt(dom, key, path, 0, int.MaxValue);
        }

        // A scenery's worship block: every key optional, a missing one keeps the original's value for the id (plan F12.5).
        private static WorshipSiteDefinition WorshipSiteFromDom(BJObject dom, string path, ContentTrust trust)
        {
            BJObject block = DomFields.OptionalObject(dom, "worship", path);
            if (block == null)
            {
                return null;
            }

            string id = DomFields.RequiredString(dom, "id", path);
            WorshipSiteDefinition original = WorshipSiteDefinition.For(id) ?? WorshipSiteDefinition.Original;
            string blockPath = DomFields.Path(path, "worship");
            var keys = new string[original.Keys.Count];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = original.Keys[i];
            }

            DomFields.CheckKeys(block, blockPath, trust, keys);
            int[] values = RuleValuesFromDom(block, original);
            return Wrap(blockPath, () => new WorshipSiteDefinition(values));
        }

        private static BJObject RuleSetToDom(IntRuleSet rules)
        {
            var dom = new BJObject();
            for (int i = 0; i < rules.Keys.Count; i++)
            {
                dom.Add(rules.Keys[i], rules.Values[i]);
            }

            return dom;
        }

        // Every key optional: a missing one keeps the original's value.
        private static int[] RuleValuesFromDom(BJObject dom, IntRuleSet original)
        {
            var values = new int[original.Keys.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.OptionalInt(dom, original.Keys[i], original.Section, original.Values[i], 0, int.MaxValue);
            }

            return values;
        }

        private static T RuleSetFromDom<T>(BJObject dom, ContentTrust trust, T original, Func<int[], T> build)
            where T : IntRuleSet
        {
            if (dom == null)
            {
                return original;
            }

            var keys = new string[original.Keys.Count];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = original.Keys[i];
            }

            DomFields.CheckKeys(dom, original.Section, trust, keys);
            int[] values = RuleValuesFromDom(dom, original);
            return Wrap(original.Section, () => build(values));
        }

        private static WaitRules WaitFromDom(BJObject dom, ContentTrust trust)
        {
            WaitRules original = WaitRules.Original;
            if (dom == null)
            {
                return original;
            }

            var keys = new string[original.Keys.Count + 1];
            for (int i = 0; i < original.Keys.Count; i++)
            {
                keys[i] = original.Keys[i];
            }

            keys[keys.Length - 1] = "idleActions";
            DomFields.CheckKeys(dom, original.Section, trust, keys);
            int[] values = RuleValuesFromDom(dom, original);
            IReadOnlyList<IdleActionDefinition> actions = original.IdleActions;
            if (DomFields.OptionalArray(dom, "idleActions", original.Section) != null)
            {
                const string path = "behaviour.wait.idleActions";
                BJArray list = DomFields.RequiredArray(dom, "idleActions", original.Section);
                var read = new IdleActionDefinition[list.Count];
                for (int i = 0; i < read.Length; i++)
                {
                    string itemPath = DomFields.Index(path, i);
                    BJObject item = DomFields.AsObject(list[i], itemPath);
                    DomFields.CheckKeys(item, itemPath, trust, IdleActionKeys);
                    UnitRole role = ParseRole(DomFields.RequiredString(item, "role", itemPath), DomFields.Path(itemPath, "role"));
                    string needs = DomFields.OptionalString(item, "needs", itemPath, "nothing");
                    if (needs != "nothing" && needs != "alone-in-cell")
                    {
                        throw new ContentFormatException(DomFields.Path(itemPath, "needs"), "unknown condition \"" + needs + "\"");
                    }

                    int turns = DomFields.RequiredInt(item, "turns", itemPath, 1, ushort.MaxValue);
                    int weight = DomFields.OptionalInt(item, "weight", itemPath, 1, 1, 1 << 20);
                    read[i] = Wrap(itemPath, () => new IdleActionDefinition(role, turns, needs == "alone-in-cell", weight));
                }

                actions = read;
            }

            return Wrap(original.Section, () => new WaitRules(values, actions));
        }

        private static readonly string[] UnitBodyKeys = { "scale", "hold", "faces" };

        // A unit's body: its size, hand point per pose (x, y, z) and faces per pose.
        private static BJObject BodyToDom(UnitBody body)
        {
            var dom = new BJObject();
            dom.Add("scale", body.Scale);
            var hold = new BJArray(body.HoldPoints.Count);
            foreach (int v in body.HoldPoints)
            {
                hold.Add(v);
            }

            dom.Add("hold", hold);
            var faces = new BJArray(body.PoseCount);
            for (int p = 0; p < body.PoseCount; p++)
            {
                faces.Add(body.Faces(p) != null ? body.Faces(p).ToString() : string.Empty);
            }

            dom.Add("faces", faces);
            return dom;
        }

        private static UnitBody BodyFromDom(BJObject dom, string path, ContentTrust trust)
        {
            if (dom == null)
            {
                return null;
            }

            DomFields.CheckKeys(dom, path, trust, UnitBodyKeys);
            BJArray holdDom = DomFields.RequiredArray(dom, "hold", path);
            var hold = new int[holdDom.Count];
            for (int i = 0; i < hold.Length; i++)
            {
                hold[i] = DomFields.AsInt(holdDom[i], DomFields.Index(DomFields.Path(path, "hold"), i));
            }

            string[] lines = Strings(dom, "faces", path);
            BuildingFaceSet[] faces = null;
            if (lines != null)
            {
                faces = new BuildingFaceSet[lines.Length];
                for (int i = 0; i < lines.Length; i++)
                {
                    try
                    {
                        faces[i] = lines[i].Length == 0 ? null : BuildingFaceSet.Parse(lines[i]);
                    }
                    catch (FormatException e)
                    {
                        throw new ContentFormatException(DomFields.Index(DomFields.Path(path, "faces"), i), e.Message);
                    }
                }
            }

            int scale = DomFields.RequiredInt(dom, "scale", path, 1, int.MaxValue);
            return Wrap(path, () => new UnitBody(scale, hold, faces));
        }

        // A scenery's breakable faces: an optional line (null when absent).
        private static BuildingFaceSet SceneryFaces(BJObject dom, string path)
        {
            string line = DomFields.OptionalString(dom, "faces", path, null);
            if (line == null)
            {
                return null;
            }

            try
            {
                return BuildingFaceSet.Parse(line);
            }
            catch (FormatException e)
            {
                throw new ContentFormatException(DomFields.Path(path, "faces"), e.Message);
            }
        }

        // An optional array of strings (null when absent).
        private static BuildingFaceSet[] FaceSets(BJObject dom, string path)
        {
            string[] lines = Strings(dom, "faces", path);
            if (lines == null)
            {
                return null;
            }

            var sets = new BuildingFaceSet[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                try
                {
                    sets[i] = BuildingFaceSet.Parse(lines[i]);
                }
                catch (FormatException e)
                {
                    throw new ContentFormatException(DomFields.Index(DomFields.Path(path, "faces"), i), e.Message);
                }
            }

            return sets;
        }

        private static string[] Strings(BJObject dom, string key, string path)
        {
            BJArray list = DomFields.OptionalArray(dom, key, path);
            if (list == null)
            {
                return null;
            }

            var values = new string[list.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.AsString(list[i], DomFields.Index(DomFields.Path(path, key), i));
            }

            return values;
        }

        private static SceneryRoles? SceneryRolesFromDom(BJObject dom, string path)
        {
            if (DomFields.OptionalArray(dom, "roles", path) == null)
            {
                return null;
            }

            BJArray list = DomFields.RequiredArray(dom, "roles", path);
            SceneryRoles roles = SceneryRoles.None;
            for (int i = 0; i < list.Count; i++)
            {
                string itemPath = DomFields.Index(DomFields.Path(path, "roles"), i);
                string name = DomFields.AsString(list[i], itemPath);
                roles |= Wrap(itemPath, () => SceneryDefinition.ParseRole(name));
            }

            return roles;
        }

        private static WaitWhenDone ParseWaits(string name, WaitWhenDone fallback, string path)
        {
            if (name == null)
            {
                return fallback;
            }

            int index = Array.IndexOf(WaitWhenDoneNames, name);
            if (index < 0)
            {
                throw new ContentFormatException(path, "unknown wait rule \"" + name + "\"");
            }

            return (WaitWhenDone)index;
        }

        private static BJObject BuildingToDom(BuildingDefinition building)
        {
            var dom = new BJObject();
            dom.Add("id", building.Id);
            dom.Add("woodCost", building.WoodCost);
            dom.Add("maxBuilders", building.MaxBuilders);
            dom.Add("flattenBuilders", building.FlattenBuilders);
            dom.Add("flattenStep", building.FlattenStep);
            dom.Add("workRadius", building.WorkRadius);
            dom.Add("startWoodUnits", building.StartWoodUnits);
            dom.Add("room", building.Room);
            dom.Add("housing", building.Housing);
            dom.Add("sprogTurns", building.SprogTurns);
            if (building.SprogStartShort != 0)
            {
                dom.Add("sprogStartShort", building.SprogStartShort);
            }

            if (building.UpgradeTo != null)
            {
                dom.Add("upgradeTo", building.UpgradeTo);
            }

            dom.Add("upgradeTurns", building.UpgradeTurns);
            dom.Add("damageLimit", building.DamageLimit);
            dom.Add("mapShadow", building.MapShadow);
            if (building.Height > 0)
            {
                dom.Add("height", building.Height);
            }

            if (building.LookFootprints.Count > 0)
            {
                var looks = new BJArray(building.LookFootprints.Count);
                foreach (string footprint in building.LookFootprints)
                {
                    looks.Add(footprint);
                }

                dom.Add("lookFootprints", looks);
            }

            if (building.Faces.Count > 0)
            {
                var faces = new BJArray(building.Faces.Count);
                foreach (BuildingFaceSet set in building.Faces)
                {
                    faces.Add(set.ToString());
                }

                dom.Add("faces", faces);
            }

            dom.Add("smokePoint", building.SmokePoint);
            if (building.AttachOffsets.Count > 0)
            {
                var sets = new BJArray(building.AttachOffsets.Count);
                foreach (int[] set in building.AttachOffsets)
                {
                    var values = new BJArray(set.Length);
                    foreach (int value in set)
                    {
                        values.Add(value);
                    }

                    sets.Add(values);
                }

                dom.Add("attachOffsets", sets);
            }

            dom.Add("settleStep", building.SettleStep);
            dom.Add("explodeLimit", building.ExplodeLimit);
            dom.Add("canSink", building.CanSink);
            dom.Add("footprint", building.Footprint);
            dom.Add("roles", Names(BuildingDefinition.RoleNamesOf(building.Roles)));
            dom.Add("info", Names(BuildingDefinition.InfoNamesOf(building.Info)));
            dom.Add("sprogUnit", building.SprogUnit);
            dom.Add("explodeEffect", building.ExplodeEffect);
            dom.Add("guardPoint", building.GuardPoint);
            if (building.Trains != null)
            {
                dom.Add("trains", building.Trains);
            }

            if (building.Makes != null)
            {
                dom.Add("makes", building.Makes);
                dom.Add("exitAhead", building.ExitAhead);
                dom.Add("exitTurn", building.ExitTurn);
                dom.Add("exitLift", building.ExitLift);
                dom.Add("workerLift", building.WorkerLift);
            }

            if (building.ChannelEffect != null)
            {
                dom.Add("channelEffect", building.ChannelEffect);
            }

            return dom;
        }

        private static BJArray Names(string[] names)
        {
            var array = new BJArray(names.Length);
            foreach (string name in names)
            {
                array.Add(name);
            }

            return array;
        }

        private static BuildingDefinition BuildingFromDom(BJObject dom, string path)
        {
            var values = new BuildingDefinitionValues
            {
                WoodCost = Int(dom, "woodCost", path),
                MaxBuilders = Int(dom, "maxBuilders", path),
                FlattenBuilders = Int(dom, "flattenBuilders", path),
                FlattenStep = Int(dom, "flattenStep", path),
                WorkRadius = Int(dom, "workRadius", path),
                StartWoodUnits = Int(dom, "startWoodUnits", path),
                Room = Int(dom, "room", path),
                Housing = Int(dom, "housing", path),
                SprogTurns = Int(dom, "sprogTurns", path),
                SprogStartShort = OptionalCount(dom, "sprogStartShort", path) ?? 0,
                UpgradeTo = DomFields.OptionalString(dom, "upgradeTo", path, null),
                UpgradeTurns = Int(dom, "upgradeTurns", path),
                DamageLimit = Int(dom, "damageLimit", path),
                MapShadow = OptionalCount(dom, "mapShadow", path) ?? 0,
                Height = OptionalCount(dom, "height", path) ?? 0,
                LookFootprints = Strings(dom, "lookFootprints", path),
                Faces = FaceSets(dom, path),
                SmokePoint = OptionalCount(dom, "smokePoint", path) ?? 0,
                AttachOffsets = AttachOffsets(dom, path),
                SettleStep = Int(dom, "settleStep", path),
                ExplodeLimit = Int(dom, "explodeLimit", path),
                CanSink = DomFields.OptionalBool(dom, "canSink", path, true),
                Footprint = DomFields.RequiredString(dom, "footprint", path),
                Roles = (BuildingRoles)Flags(dom, "roles", path, n => (int)BuildingDefinition.ParseRole(n)),
                Info = (InfoModules)Flags(dom, "info", path, n => (int)BuildingDefinition.ParseInfo(n)),
                SprogUnit = DomFields.OptionalString(dom, "sprogUnit", path, null),
                ExplodeEffect = DomFields.OptionalString(dom, "explodeEffect", path, null),
                GuardPoint = OptionalCount(dom, "guardPoint", path),
                Trains = DomFields.OptionalString(dom, "trains", path, null),
                Makes = DomFields.OptionalString(dom, "makes", path, null),
                ExitAhead = DomFields.OptionalInt(dom, "exitAhead", path, 0, 0, 65536),
                ExitTurn = DomFields.OptionalInt(dom, "exitTurn", path, 0, -2048, 2048),
                ExitLift = DomFields.OptionalInt(dom, "exitLift", path, 0, 0, 65536),
                WorkerLift = DomFields.OptionalInt(dom, "workerLift", path, 0, 0, 65536),
                ChannelEffect = DomFields.OptionalString(dom, "channelEffect", path, null),
            };
            return new BuildingDefinition(DomFields.RequiredString(dom, "id", path), values);
        }

        // Version 5: wood in points (300 = 3 units), capacity = housing and room, spawnTime = growth time.
        private static BuildingDefinition BuildingFromV5Dom(BJObject dom, string path)
        {
            int capacity = Int(dom, "capacity", path);
            int woodPoints = Int(dom, "woodCost", path);
            var values = new BuildingDefinitionValues
            {
                WoodCost = woodPoints == 0 ? 0 : System.Math.Max(1, (woodPoints + 99) / 100),
                StartWoodUnits = 1,
                Room = capacity,
                Housing = capacity,
                SprogTurns = Int(dom, "spawnTime", path),
                DamageLimit = 2000,
                SettleStep = 2,
                ExplodeLimit = 200,
                CanSink = true,
                Footprint = V5FootprintId,
                Roles = capacity > 0 ? BuildingRoles.Housing | BuildingRoles.Sprog | BuildingRoles.AutoOccupy : BuildingRoles.None,
            };
            return new BuildingDefinition(DomFields.RequiredString(dom, "id", path), values);
        }

        private static FootprintDefinition V5Footprint() => new FootprintDefinition(V5FootprintId, new[]
        {
            new FootprintShape(1, 1, default, default, default, default, null, new[] { FootprintCellFlags.Body }),
        });

        // "attachOffsets": a list of sets of (x, height, z) for each heading quarter.
        private static int[][] AttachOffsets(BJObject dom, string path)
        {
            BJArray list = DomFields.OptionalArray(dom, "attachOffsets", path);
            if (list == null)
            {
                return null;
            }

            string listPath = DomFields.Path(path, "attachOffsets");
            var sets = new int[list.Count][];
            for (int i = 0; i < list.Count; i++)
            {
                string setPath = DomFields.Index(listPath, i);
                BJArray values = DomFields.AsArray(list[i], setPath);
                sets[i] = new int[values.Count];
                for (int v = 0; v < values.Count; v++)
                {
                    sets[i][v] = DomFields.AsInt(values[v], DomFields.Index(setPath, v));
                }
            }

            return sets;
        }

        private static int Flags(BJObject dom, string key, string path, Func<string, int> parse)
        {
            BJArray list = DomFields.OptionalArray(dom, key, path);
            int flags = 0;
            for (int i = 0; list != null && i < list.Count; i++)
            {
                string itemPath = DomFields.Index(DomFields.Path(path, key), i);
                string name = DomFields.AsString(list[i], itemPath);
                flags |= Wrap(itemPath, () => parse(name));
            }

            return flags;
        }

        private static BJObject EconomyToDom(EconomyRules economy)
        {
            var dom = new BJObject();
            dom.Add("placement", RuleSetToDom(economy.Placement));
            dom.Add("huts", RuleSetToDom(economy.Huts));
            var bands = new BJArray(economy.GrowthBands.Percents.Count);
            foreach (int percent in economy.GrowthBands.Percents)
            {
                bands.Add(percent);
            }

            dom.Add("growthBands", bands);
            var mana = new BJObject();
            mana.Add("everyTurns", economy.Mana.EveryTurns);
            var rows = new BJArray(economy.Mana.Rows.Count);
            foreach (ManaRow row in economy.Mana.Rows)
            {
                var item = new BJObject();
                item.Add("unit", row.Unit);
                item.Add("idle", row.Idle);
                item.Add("busy", row.Busy);
                item.Add("busyWhen", row.BusyWhen == ManaBusyWhen.Preaching ? "preaching" : "order");
                rows.Add(item);
            }

            mana.Add("rows", rows);
            dom.Add("mana", mana);
            dom.Add("guard", RuleSetToDom(economy.Guard));
            dom.Add("damage", RuleSetToDom(economy.Damage));
            dom.Add("ground", RuleSetToDom(economy.Ground));
            dom.Add("scorch", RuleSetToDom(economy.Scorch));
            dom.Add("visibility", RuleSetToDom(economy.Visibility));
            BJObject reincarnation = RuleSetToDom(economy.Reincarnation);
            var pillars = new BJArray(economy.Reincarnation.Pillars.Count);
            foreach (CellCoord pillar in economy.Reincarnation.Pillars)
            {
                var pair = new BJArray(2);
                pair.Add(pillar.X);
                pair.Add(pillar.Z);
                pillars.Add(pair);
            }

            reincarnation.Add("pillars", pillars);
            var waves = new BJObject();
            waves.Add("move", economy.Reincarnation.MoveWave);
            waves.Add("rebirth", economy.Reincarnation.RebirthWave);
            reincarnation.Add("waves", waves);
            reincarnation.Add("pillarScenery", economy.Reincarnation.PillarScenery);
            reincarnation.Add("moveShot", economy.Reincarnation.MoveShot);
            reincarnation.Add("pillarLanding", economy.Reincarnation.PillarLanding);
            dom.Add("reincarnation", reincarnation);
            dom.Add("sites", RuleSetToDom(economy.Sites));
            dom.Add("faces", RuleSetToDom(economy.Faces));
            dom.Add("dismantle", RuleSetToDom(economy.Dismantle));
            dom.Add("training", TrainingToDom(economy.Training));
            return dom;
        }

        private static EconomyRules EconomyFromDom(BJObject dom, ContentTrust trust)
        {
            if (dom == null)
            {
                return null;
            }

            DomFields.CheckKeys(dom, "economy", trust, EconomyKeys);
            PlacementLimits placement = RuleSetFromDom(DomFields.OptionalObject(dom, "placement", "economy"), trust, PlacementLimits.Original,
                v => new PlacementLimits(v));
            HutRules huts = RuleSetFromDom(DomFields.OptionalObject(dom, "huts", "economy"), trust, HutRules.Original, v => new HutRules(v));
            ReincarnationRules reincarnation = ReincarnationFromDom(DomFields.OptionalObject(dom, "reincarnation", "economy"), trust);
            SiteRules sites = RuleSetFromDom(DomFields.OptionalObject(dom, "sites", "economy"), trust, SiteRules.Original, v => new SiteRules(v));
            GuardRules guard = RuleSetFromDom(DomFields.OptionalObject(dom, "guard", "economy"), trust, GuardRules.Original, v => new GuardRules(v));
            DamageRules damage = RuleSetFromDom(DomFields.OptionalObject(dom, "damage", "economy"), trust, DamageRules.Original, v => new DamageRules(v));
            GroundRules ground = RuleSetFromDom(DomFields.OptionalObject(dom, "ground", "economy"), trust, GroundRules.Original, v => new GroundRules(v));
            ScorchRules scorch = RuleSetFromDom(DomFields.OptionalObject(dom, "scorch", "economy"), trust, ScorchRules.Original, v => new ScorchRules(v));
            FaceRules faces = RuleSetFromDom(DomFields.OptionalObject(dom, "faces", "economy"), trust, FaceRules.Original, v => new FaceRules(v));
            DismantleRules dismantle = RuleSetFromDom(DomFields.OptionalObject(dom, "dismantle", "economy"), trust, DismantleRules.Original,
                v => new DismantleRules(v));
            TrainingRules training = TrainingFromDom(DomFields.OptionalObject(dom, "training", "economy"), trust);
            VisibilityRules visibility = RuleSetFromDom(DomFields.OptionalObject(dom, "visibility", "economy"), trust, VisibilityRules.Original,
                v => new VisibilityRules(v));
            return new EconomyRules(placement, huts, reincarnation, sites, GrowthBandsFromDom(dom), ManaFromDom(DomFields.OptionalObject(dom, "mana", "economy"), trust),
                guard, damage, ground, scorch, faces, dismantle, training, visibility);
        }

        private static BJObject TrainingToDom(TrainingRules training)
        {
            BJObject dom = RuleSetToDom(training);
            var bands = new BJArray(training.Bands.Count);
            foreach (TrainingBand band in training.Bands)
            {
                var item = new BJObject();
                item.Add("from", band.From);
                item.Add("percent", band.Percent);
                bands.Add(item);
            }

            dom.Add("bands", bands);
            var mana = new BJArray(training.Mana.Count);
            foreach (TrainingManaRow row in training.Mana)
            {
                var item = new BJObject();
                item.Add("unit", row.Unit);
                item.Add("mana", row.Mana);
                mana.Add(item);
            }

            dom.Add("mana", mana);
            return dom;
        }

        private static TrainingRules TrainingFromDom(BJObject dom, ContentTrust trust)
        {
            TrainingRules original = TrainingRules.Original;
            if (dom == null)
            {
                return original;
            }

            string path = original.Section;
            var keys = new string[original.Keys.Count + 2];
            for (int i = 0; i < original.Keys.Count; i++)
            {
                keys[i] = original.Keys[i];
            }

            keys[keys.Length - 2] = "bands";
            keys[keys.Length - 1] = "mana";
            DomFields.CheckKeys(dom, path, trust, keys);
            int[] values = RuleValuesFromDom(dom, original);
            IReadOnlyList<TrainingBand> bands = original.Bands;
            BJArray list = DomFields.OptionalArray(dom, "bands", path);
            if (list != null)
            {
                var read = new TrainingBand[list.Count];
                for (int i = 0; i < read.Length; i++)
                {
                    string itemPath = DomFields.Index(path + ".bands", i);
                    BJObject item = DomFields.AsObject(list[i], itemPath);
                    DomFields.CheckKeys(item, itemPath, trust, TrainingBandKeys);
                    int from = DomFields.RequiredInt(item, "from", itemPath, 0, 1 << 20);
                    int percent = DomFields.RequiredInt(item, "percent", itemPath, 0, 1 << 16);
                    read[i] = new TrainingBand(from, percent);
                }

                bands = read;
            }

            IReadOnlyList<TrainingManaRow> mana = original.Mana;
            list = DomFields.OptionalArray(dom, "mana", path);
            if (list != null)
            {
                var read = new TrainingManaRow[list.Count];
                for (int i = 0; i < read.Length; i++)
                {
                    string itemPath = DomFields.Index(path + ".mana", i);
                    BJObject item = DomFields.AsObject(list[i], itemPath);
                    DomFields.CheckKeys(item, itemPath, trust, TrainingManaKeys);
                    string unit = DomFields.RequiredString(item, "unit", itemPath);
                    int cost = DomFields.RequiredInt(item, "mana", itemPath, 0, 1 << 20);
                    read[i] = Wrap(itemPath, () => new TrainingManaRow(unit, cost));
                }

                mana = read;
            }

            return Wrap(path, () => new TrainingRules(values, bands, mana));
        }

        private static GrowthBands GrowthBandsFromDom(BJObject economy)
        {
            BJArray list = DomFields.OptionalArray(economy, "growthBands", "economy");
            if (list == null)
            {
                return GrowthBands.Original;
            }

            var percents = new int[list.Count];
            for (int i = 0; i < percents.Length; i++)
            {
                percents[i] = DomFields.AsInt(list[i], DomFields.Index("economy.growthBands", i));
            }

            return Wrap("economy.growthBands", () => new GrowthBands(percents));
        }

        private static ManaRules ManaFromDom(BJObject dom, ContentTrust trust)
        {
            const string path = "economy.mana";
            if (dom == null)
            {
                return ManaRules.Original;
            }

            DomFields.CheckKeys(dom, path, trust, ManaKeys);
            int everyTurns = DomFields.OptionalInt(dom, "everyTurns", path, ManaRules.Original.EveryTurns, 1, ushort.MaxValue);
            IReadOnlyList<ManaRow> rows = ManaRules.Original.Rows;
            BJArray list = DomFields.OptionalArray(dom, "rows", path);
            if (list != null)
            {
                var read = new ManaRow[list.Count];
                for (int i = 0; i < read.Length; i++)
                {
                    string itemPath = DomFields.Index(path + ".rows", i);
                    BJObject item = DomFields.AsObject(list[i], itemPath);
                    DomFields.CheckKeys(item, itemPath, trust, ManaRowKeys);
                    string busyWhen = DomFields.OptionalString(item, "busyWhen", itemPath, "order");
                    if (busyWhen != "order" && busyWhen != "preaching")
                    {
                        throw new ContentFormatException(DomFields.Path(itemPath, "busyWhen"), "unknown condition \"" + busyWhen + "\"");
                    }

                    string unit = DomFields.RequiredString(item, "unit", itemPath);
                    int idle = DomFields.RequiredInt(item, "idle", itemPath, 0, 1 << 20);
                    int busy = DomFields.RequiredInt(item, "busy", itemPath, 0, 1 << 20);
                    read[i] = Wrap(itemPath, () => new ManaRow(unit, idle, busy, busyWhen == "preaching" ? ManaBusyWhen.Preaching : ManaBusyWhen.Order));
                }

                rows = read;
            }

            return Wrap(path, () => new ManaRules(everyTurns, rows));
        }

        private static ReincarnationRules ReincarnationFromDom(BJObject dom, ContentTrust trust)
        {
            ReincarnationRules original = ReincarnationRules.Original;
            if (dom == null)
            {
                return original;
            }

            var keys = new string[original.Keys.Count + 5];
            for (int i = 0; i < original.Keys.Count; i++)
            {
                keys[i] = original.Keys[i];
            }

            keys[keys.Length - 2] = "pillars";
            keys[keys.Length - 1] = "waves";
            keys[keys.Length - 3] = "pillarScenery";
            keys[keys.Length - 4] = "moveShot";
            keys[keys.Length - 5] = "pillarLanding";
            DomFields.CheckKeys(dom, original.Section, trust, keys);
            int[] values = RuleValuesFromDom(dom, original);
            IReadOnlyList<CellCoord> pillars = original.Pillars;
            BJArray list = DomFields.OptionalArray(dom, "pillars", original.Section);
            if (list != null)
            {
                var read = new CellCoord[list.Count];
                for (int i = 0; i < read.Length; i++)
                {
                    string itemPath = DomFields.Index(original.Section + ".pillars", i);
                    BJArray pair = DomFields.AsArray(list[i], itemPath);
                    if (pair.Count != 2)
                    {
                        throw new ContentFormatException(itemPath, "two numbers expected");
                    }

                    read[i] = new CellCoord(DomFields.AsInt(pair[0], DomFields.Index(itemPath, 0)), DomFields.AsInt(pair[1], DomFields.Index(itemPath, 1)));
                }

                pillars = read;
            }

            string moveWave = original.MoveWave;
            string rebirthWave = original.RebirthWave;
            BJObject waves = DomFields.OptionalObject(dom, "waves", original.Section);
            if (waves != null)
            {
                string wavesPath = original.Section + ".waves";
                DomFields.CheckKeys(waves, wavesPath, trust, WaveKeys);
                moveWave = DomFields.OptionalString(waves, "move", wavesPath, moveWave);
                rebirthWave = DomFields.OptionalString(waves, "rebirth", wavesPath, rebirthWave);
            }

            string pillarScenery = DomFields.OptionalString(dom, "pillarScenery", original.Section, original.PillarScenery);
            string moveShot = DomFields.OptionalString(dom, "moveShot", original.Section, original.MoveShot);
            string pillarLanding = DomFields.OptionalString(dom, "pillarLanding", original.Section, original.PillarLanding);
            return Wrap(original.Section, () => new ReincarnationRules(values, pillars, moveWave, rebirthWave, pillarScenery, moveShot, pillarLanding));
        }

        /// <summary>Indented JSON (2 spaces, '\n' line ends, final newline): the source format of the repository.</summary>
        public static string ToJson(GameDefinitions definitions) => ContentJson.Write(ToDom(definitions));

        /// <summary>Reads definitions from JSON.</summary>
        /// <exception cref="ContentFormatException">Invalid JSON or definitions.</exception>
        public static GameDefinitions FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The binary <c>.bjson</c> file (kind "PDEF").</summary>
        public static byte[] ToBinary(GameDefinitions definitions) => ContentContainer.Encode(ToDom(definitions), BinaryKind, CurrentVersion);

        /// <summary>Reads definitions from a <c>.bjson</c> file.</summary>
        /// <exception cref="ContentFormatException">Wrong kind, corrupted or invalid.</exception>
        public static GameDefinitions FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, BinaryKind, trust), trust);

        /// <summary>File name of a role ("brave", "angel-of-death"â€¦).</summary>
        public static string RoleName(UnitRole role)
        {
            int index = (int)role;
            if (index >= UnitRoleNames.All.Count)
            {
                throw new ArgumentException("no name for unit role " + role, nameof(role));
            }

            return UnitRoleNames.All[index];
        }

        private static UnitRole ParseRole(string name, string path)
        {
            for (int i = 0; i < UnitRoleNames.All.Count; i++)
            {
                if (UnitRoleNames.All[i] == name)
                {
                    return (UnitRole)i;
                }
            }

            throw new ContentFormatException(path, "unknown unit role \"" + name + "\"");
        }

        private static BJObject ProfileToDom(MovementProfile p)
        {
            var dom = new BJObject();
            dom.Add("id", p.Id);
            dom.Add("domain", DomainNames[(int)p.Domain]);
            if (p.Layer != null)
            {
                dom.Add("layer", p.Layer);
            }

            dom.Add("height", HeightNames[(int)p.Height]);
            dom.Add("turnRate", p.TurnRate);
            dom.Add("speedJitterPercent", p.SpeedJitterPercent);
            dom.Add("accelerates", p.Accelerates);
            dom.Add("turnSlowdownAngle", p.TurnSlowdownAngle);
            dom.Add("turnSlowdownDivisor", p.TurnSlowdownDivisor);
            dom.Add("accelerateNumerator", p.AccelerateNumerator);
            dom.Add("brakeNumerator", p.BrakeNumerator);
            dom.Add("minMovingSpeed", p.MinMovingSpeed);
            dom.Add("stopSpeed", p.StopSpeed);
            dom.Add("catchUpPercent", p.CatchUpPercent);
            dom.Add("groupPaceNumerator", p.GroupPaceNumerator);
            dom.Add("groupPlaceSlack", p.GroupPlaceSlack);
            dom.Add("maxHeightStep", p.MaxHeightStep);
            if (p.Slope != null)
            {
                dom.Add("slope", IntsToDom(SlopeKeys, p.Slope.LookAhead, p.Slope.MaxDrop, p.Slope.Divisor, p.Slope.MinStep));
            }

            if (p.Flight != null)
            {
                FlightProfile f = p.Flight;
                dom.Add("flight", IntsToDom(FlightKeys, f.CruiseHeight, f.CruiseHeightOverStructures, f.ClimbRate, f.DescentRate,
                    f.LookAheadSamples, f.LookAheadStepPercent));
            }

            if (p.Body != null)
            {
                BJObject bodyDom = IntsToDom(BodyKeys, p.Body.MoveFraction, p.Body.MinMove, p.Body.BodyFraction, p.Body.MinBody);
                if (p.Body.Leads)
                {
                    bodyDom.Add("leads", true);
                }

                if (p.Body.LeanCap > 0)
                {
                    bodyDom.Add("leanDivisor", p.Body.LeanDivisor);
                    bodyDom.Add("leanCap", p.Body.LeanCap);
                }

                dom.Add("body", bodyDom);
            }

            if (p.Push != null)
            {
                PushProfile s = p.Push;
                BJObject pushDom = IntsToDom(PushKeys, s.MaxAcross, s.MaxVertical, s.WaterFriction, s.LandFriction, s.AirFriction, s.SpinScale,
                    s.SpinRandom, s.SpinDecay, s.LandSpinDecay, s.RollDivisor, s.RollCap, s.RollMinSpin);
                if (s.Gravity != PushProfile.DefaultGravity)
                {
                    pushDom.Add("gravity", s.Gravity);
                }

                dom.Add("push", pushDom);
            }

            dom.Add("avoidance", AvoidanceNames[(int)p.Avoidance]);
            dom.Add("avoidanceRadius", p.AvoidanceRadius);
            return dom;
        }

        private static MovementProfile ProfileFromDom(BJObject dom, string path, ContentTrust trust)
        {
            int[] slope = Part(dom, "slope", path, trust, SlopeKeys);
            int[] flight = Part(dom, "flight", path, trust, FlightKeys);
            BodyTurn body = BodyPart(dom, path, trust);
            int[] push = PushPart(dom, path, trust);
            return new MovementProfile(
                DomFields.RequiredString(dom, "id", path),
                (MovementDomain)Name(DomainNames, DomFields.RequiredString(dom, "domain", path), DomFields.Path(path, "domain")),
                DomFields.OptionalString(dom, "layer", path, null),
                (HeightMode)Name(HeightNames, DomFields.RequiredString(dom, "height", path), DomFields.Path(path, "height")),
                Int(dom, "turnRate", path),
                Int(dom, "speedJitterPercent", path),
                DomFields.OptionalBool(dom, "accelerates", path, false),
                Int(dom, "turnSlowdownAngle", path),
                Int(dom, "turnSlowdownDivisor", path),
                Int(dom, "accelerateNumerator", path),
                Int(dom, "brakeNumerator", path),
                Int(dom, "minMovingSpeed", path),
                Int(dom, "stopSpeed", path),
                Int(dom, "catchUpPercent", path),
                Int(dom, "groupPaceNumerator", path),
                Int(dom, "groupPlaceSlack", path),
                Int(dom, "maxHeightStep", path),
                slope == null ? null : new SlopeStep(slope[0], slope[1], slope[2], slope[3]),
                flight == null ? null : new FlightProfile(flight[0], flight[1], flight[2], flight[3], flight[4], flight[5]),
                body,
                push == null ? null : new PushProfile(push[0], push[1], push[2], push[3], push[4], push[5], push[6], push[7], push[8], push[9],
                    push[10], push[11], push[12]),
                (AvoidanceGroup)Name(AvoidanceNames, DomFields.RequiredString(dom, "avoidance", path), DomFields.Path(path, "avoidance")),
                Int(dom, "avoidanceRadius", path));
        }

        private static string[] WithKeys(string[] keys, params string[] more)
        {
            var all = new string[keys.Length + more.Length];
            keys.CopyTo(all, 0);
            more.CopyTo(all, keys.Length);
            return all;
        }

        // The push part: the PushKeys, then the optional gravity (PushProfile.DefaultGravity when absent).
        private static BodyTurn BodyPart(BJObject dom, string path, ContentTrust trust)
        {
            BJObject part = DomFields.OptionalObject(dom, "body", path);
            if (part == null)
            {
                return null;
            }

            string partPath = DomFields.Path(path, "body");
            DomFields.CheckKeys(part, partPath, trust, BodyAllowedKeys);
            int[] v = IntsFromDom(part, partPath, BodyKeys);
            return new BodyTurn(v[0], v[1], v[2], v[3], DomFields.OptionalBool(part, "leads", partPath, false),
                DomFields.OptionalInt(part, "leanDivisor", partPath, 0, 0, short.MaxValue), DomFields.OptionalInt(part, "leanCap", partPath, 0, 0, short.MaxValue));
        }

        private static int[] PushPart(BJObject dom, string path, ContentTrust trust)
        {
            BJObject part = DomFields.OptionalObject(dom, "push", path);
            if (part == null)
            {
                return null;
            }

            string partPath = DomFields.Path(path, "push");
            DomFields.CheckKeys(part, partPath, trust, PushAllowedKeys);
            int[] values = IntsFromDom(part, partPath, PushKeys);
            Array.Resize(ref values, PushKeys.Length + 1);
            values[PushKeys.Length] = DomFields.OptionalInt(part, "gravity", partPath, PushProfile.DefaultGravity, 0, short.MaxValue);
            return values;
        }

        private static int[] Part(BJObject dom, string key, string path, ContentTrust trust, string[] keys)
        {
            BJObject part = DomFields.OptionalObject(dom, key, path);
            if (part == null)
            {
                return null;
            }

            DomFields.CheckKeys(part, DomFields.Path(path, key), trust, keys);
            return IntsFromDom(part, DomFields.Path(path, key), keys);
        }

        private static BJObject IntsToDom(string[] keys, params int[] values)
        {
            var dom = new BJObject();
            for (int i = 0; i < keys.Length; i++)
            {
                dom.Add(keys[i], values[i]);
            }

            return dom;
        }

        private static int[] IntsFromDom(BJObject dom, string path, string[] keys)
        {
            var values = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                values[i] = Int(dom, keys[i], path);
            }

            return values;
        }

        private static int Name(string[] names, string name, string path)
        {
            int index = Array.IndexOf(names, name);
            if (index < 0)
            {
                throw new ContentFormatException(path, "unknown value \"" + name + "\"");
            }

            return index;
        }

        private static BJObject NavigationToDom(NavigationRules navigation)
        {
            var dom = new BJObject();
            var layers = new BJArray(navigation.Layers.Count);
            for (int i = 0; i < navigation.Layers.Count; i++)
            {
                NavLayerDefinition layer = navigation.Layers[i];
                var layerDom = new BJObject();
                layerDom.Add("id", layer.Id);
                layerDom.Add("medium", MediumNames[(int)layer.Medium]);
                layerDom.Add("minClearance", (int)layer.MinClearance);
                layerDom.Add("respectsNoAccess", layer.RespectsNoAccess);
                if (layer.SlopeCost != null)
                {
                    NavSlopeCost c = layer.SlopeCost;
                    layerDom.Add("slopeCost", IntsToDom(SlopeCostKeys, c.LookAhead, c.MaxDrop, c.Divisor, c.MaxFactor));
                }

                layers.Add(layerDom);
            }

            dom.Add("layers", layers);
            dom.Add("approachRadiusNodes", navigation.ApproachRadiusNodes);
            dom.Add("pathMargin", navigation.PathMargin);
            dom.Add("shorePointsPerEdge", navigation.ShorePointsPerEdge);
            dom.Add("searchesPerTick", navigation.SearchesPerTick);
            dom.Add("expansionsPerTick", navigation.ExpansionsPerTick);
            dom.Add("maxExpansionsPerSearch", navigation.MaxExpansionsPerSearch);
            dom.Add("maxWaypoints", navigation.MaxWaypoints);
            dom.Add("shareStartRadiusCells", navigation.ShareStartRadiusCells);
            dom.Add("failedCacheEntries", navigation.FailedCacheEntries);
            dom.Add("failedCacheSeconds", navigation.FailedCacheSeconds);
            dom.Add("refineAheadLegs", navigation.RefineAheadLegs);
            return dom;
        }

        private static NavigationRules NavigationFromDom(BJObject dom, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, "navigation", trust, NavigationKeys);
            BJArray layersDom = DomFields.RequiredArray(dom, "layers", "navigation");
            var layers = new NavLayerDefinition[layersDom.Count];
            for (int i = 0; i < layers.Length; i++)
            {
                string path = DomFields.Index("navigation.layers", i);
                BJObject layerDom = DomFields.AsObject(layersDom[i], path);
                DomFields.CheckKeys(layerDom, path, trust, NavLayerKeys);
                string medium = DomFields.RequiredString(layerDom, "medium", path);
                int mediumIndex = Array.IndexOf(MediumNames, medium);
                if (mediumIndex < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "medium"), "unknown medium \"" + medium + "\"");
                }

                int[] slopeCost = Part(layerDom, "slopeCost", path, trust, SlopeCostKeys);
                layers[i] = Wrap(path, () => new NavLayerDefinition(
                    DomFields.RequiredString(layerDom, "id", path),
                    (NavMedium)mediumIndex,
                    DomFields.RequiredInt(layerDom, "minClearance", path, 0, NavLayerDefinition.MaxClearance),
                    DomFields.OptionalBool(layerDom, "respectsNoAccess", path, true),
                    slopeCost == null ? null : new NavSlopeCost(slopeCost[0], slopeCost[1], slopeCost[2], slopeCost[3])));
            }

            return Wrap("navigation", () => new NavigationRules(layers,
                DomFields.OptionalInt(dom, "approachRadiusNodes", "navigation", NavigationRules.DefaultApproachRadiusNodes, 0, 64),
                DomFields.OptionalInt(dom, "pathMargin", "navigation", NavigationRules.DefaultPathMargin, 0, NavLayerDefinition.MaxClearance),
                DomFields.OptionalInt(dom, "shorePointsPerEdge", "navigation", NavigationRules.DefaultShorePointsPerEdge, 1, 64),
                DomFields.OptionalInt(dom, "searchesPerTick", "navigation", NavigationRules.DefaultSearchesPerTick, 1, 4096),
                DomFields.OptionalInt(dom, "expansionsPerTick", "navigation", NavigationRules.DefaultExpansionsPerTick, 1, int.MaxValue),
                DomFields.OptionalInt(dom, "maxExpansionsPerSearch", "navigation", NavigationRules.DefaultMaxExpansionsPerSearch, 1, int.MaxValue),
                DomFields.OptionalInt(dom, "maxWaypoints", "navigation", NavigationRules.DefaultMaxWaypoints, 1, 1024),
                DomFields.OptionalInt(dom, "shareStartRadiusCells", "navigation", NavigationRules.DefaultShareStartRadiusCells, 0, 64),
                DomFields.OptionalInt(dom, "failedCacheEntries", "navigation", NavigationRules.DefaultFailedCacheEntries, 1, 4096),
                DomFields.OptionalInt(dom, "failedCacheSeconds", "navigation", NavigationRules.DefaultFailedCacheSeconds, 0, 3600),
                DomFields.OptionalInt(dom, "refineAheadLegs", "navigation", NavigationRules.DefaultRefineAheadLegs, 1, 256)));
        }

        private static int Int(BJObject dom, string key, string path) => DomFields.RequiredInt(dom, key, path, 0, int.MaxValue);

        // A cap of the rules: required from version 2, the original's value in a version 1 file.
        private static int Cap(BJObject rulesDom, string key, int version, int versionOneValue) =>
            version >= 2
                ? Int(rulesDom, key, "rules")
                : DomFields.OptionalInt(rulesDom, key, "rules", versionOneValue, 0, int.MaxValue);

        // A field required from version <paramref name="since"/>, read as optional (with its default) in older files.
        private static int FromVersion(BJObject dom, string key, int version, int since, int olderValue, int min, int max) =>
            version >= since
                ? DomFields.RequiredInt(dom, key, "rules", min, max)
                : DomFields.OptionalInt(dom, key, "rules", olderValue, min, max);

        private static T[] ReadList<T>(BJObject root, string key, ContentTrust trust, string[] keys, Func<T, string> idOf,
            Func<BJObject, string, T> read)
        {
            BJArray array = DomFields.OptionalArray(root, key, string.Empty);
            var items = new T[array?.Count ?? 0];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < items.Length; i++)
            {
                string path = DomFields.Index(key, i);
                BJObject dom = DomFields.AsObject(array[i], path);
                if (keys != null)
                {
                    DomFields.CheckKeys(dom, path, trust, keys);
                }

                items[i] = Wrap(path, () => read(dom, path));
                if (!ids.Add(idOf(items[i])))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "\"" + idOf(items[i]) + "\" is listed twice");
                }
            }

            return items;
        }

        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }
    }
}
