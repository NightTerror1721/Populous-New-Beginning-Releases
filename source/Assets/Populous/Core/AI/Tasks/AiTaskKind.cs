namespace Populous.AI.Tasks
{
    /// <summary>
    /// What a task does (AI design, catalogue "Task kinds"). Each kind has one stateless handler. Values are stable (saves,
    /// traces, Lua); new kinds are appended.
    /// </summary>
    public enum AiTaskKind : byte
    {
        /// <summary>Not a task.</summary>
        None = 0,

        /// <summary>Construction: place a plan and build it.</summary>
        Build = 1,

        /// <summary>Construction: bring a damaged or unfinished building back to full.</summary>
        Repair = 2,

        /// <summary>Wood: bring wood to a plan.</summary>
        FetchWood = 3,

        /// <summary>Wood: one batch towards the stock band.</summary>
        StockWood = 4,

        /// <summary>Wood: take loose piles.</summary>
        CollectPiles = 5,

        /// <summary>Wood: dismantle a building for its wood.</summary>
        Dismantle = 6,

        /// <summary>Economy: put people in huts.</summary>
        House = 7,

        /// <summary>Economy: take people out of huts and hand them over.</summary>
        Unhouse = 8,

        /// <summary>Economy: bring new people to the centre.</summary>
        BringBack = 9,

        /// <summary>Economy: fetch people far away.</summary>
        FetchLost = 10,

        /// <summary>Economy: worship at a site.</summary>
        Worship = 11,

        /// <summary>Shaman: convert wildmen.</summary>
        ConvertWild = 12,

        /// <summary>Training: train units.</summary>
        Train = 13,

        /// <summary>Defence: answer a threat.</summary>
        Defend = 14,

        /// <summary>Defence: keep a guard post staffed.</summary>
        Guard = 15,

        /// <summary>Defence: patrol.</summary>
        Patrol = 16,

        /// <summary>Defence: fill a tower.</summary>
        PopulateTower = 17,

        /// <summary>Defence: guard the shaman.</summary>
        DefendShaman = 18,

        /// <summary>Defence: scatter from a spell.</summary>
        Scatter = 19,

        /// <summary>Defence: shelter people in huts.</summary>
        Shelter = 20,

        /// <summary>Military: an attack with a squad.</summary>
        Attack = 21,

        /// <summary>Military: spies sabotage.</summary>
        Sabotage = 22,

        /// <summary>Military: preachers convert.</summary>
        Preach = 23,

        /// <summary>Military: ghost army.</summary>
        SendGhosts = 24,

        /// <summary>Military: send everyone somewhere.</summary>
        SendAllTo = 25,

        /// <summary>Shaman: cast one spell.</summary>
        CastSpell = 26,

        /// <summary>Terrain: land bridge.</summary>
        Bridge = 27,

        /// <summary>Terrain: lower an obstacle (erosion pass).</summary>
        Pass = 28,

        /// <summary>Terrain: cut a neck.</summary>
        Cut = 29,

        /// <summary>Terrain: swamp an approach.</summary>
        Swamp = 30,

        /// <summary>Terrain: flatten land.</summary>
        Flatten = 31,

        /// <summary>Transport: carry a squad.</summary>
        Ferry = 32,

        /// <summary>Transport: bring a vehicle home.</summary>
        FetchVehicle = 33,

        /// <summary>Transport: patrol with vehicles.</summary>
        VehiclePatrol = 34,

        /// <summary>Scouting: explore a route.</summary>
        Scout = 35,

        /// <summary>Scouting: watch a place.</summary>
        Watch = 36,

        /// <summary>Shaman: walk back to safety.</summary>
        Retreat = 37,

        /// <summary>Shaman: keep behind an attacking squad.</summary>
        FollowArmy = 38,

        /// <summary>Braves work a vehicle hut until the fleet is made (plan F15.10a).</summary>
        BuildVehicle = 39,
    }
}
