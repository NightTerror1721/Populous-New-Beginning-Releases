namespace Populous.Data.Definitions
{
    /// <summary>What a mover moves through (plan F7, D19).</summary>
    public enum MovementDomain : byte
    {
        /// <summary>Walks on land; plans on a land layer.</summary>
        Land = 0,

        /// <summary>Sails on water; plans on a water layer.</summary>
        Sea = 1,

        /// <summary>Flies straight over everything; no layer.</summary>
        Air = 2,
    }
}
