namespace Populous.Simulation.Matches
{
    /// <summary>
    /// Something a higher layer adds to a match when it is created (the computer AI of <c>Populous.AI</c>, later the Lua
    /// host): it gets read-only views, a command sink and may append its own systems, which run after the standard ones in
    /// the order they are added (plan F15.2). It never touches the simulation state directly.
    /// </summary>
    public interface IMatchExtension
    {
        /// <summary>Called once by <see cref="MatchFactory.Create"/>, after the level is in place and before the first tick.</summary>
        void Attach(MatchExtensionContext context);
    }
}
