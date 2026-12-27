namespace Populous.AI.Roster
{
    /// <summary>Where one of the tribe's units stands, as the AI's pickers see it.</summary>
    public enum OwnUnitPlace : byte
    {
        /// <summary>On the map, not in a building or vehicle.</summary>
        Outside = 0,

        /// <summary>Resting in one of the tribe's huts: an order brings it out.</summary>
        Resting = 1,

        /// <summary>In another building (training, tower, shed, worship): not free for other work.</summary>
        Housed = 2,

        /// <summary>Aboard a vehicle.</summary>
        InVehicle = 3,
    }
}
