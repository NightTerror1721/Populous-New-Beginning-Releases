namespace Populous.Data.Generation
{
    /// <summary>The largest height step between neighbour cells after the slope stage.</summary>
    public enum SlopeProfile : byte
    {
        /// <summary>200: everything walkable and gentle.</summary>
        Gentle = 0,

        /// <summary>384: the game's walkable step.</summary>
        Normal = 1,

        /// <summary>640: cliffs stay, a route always remains.</summary>
        Steep = 2,
    }
}
