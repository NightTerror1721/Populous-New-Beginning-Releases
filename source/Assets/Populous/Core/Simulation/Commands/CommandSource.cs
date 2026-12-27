namespace Populous.Simulation.Commands
{
    /// <summary>What kind of source issued a command. Part of the order key (after the tribe), so its values are fixed.</summary>
    public enum CommandSource : byte
    {
        /// <summary>The engine itself.</summary>
        System = 0,

        /// <summary>A player, through input and UI.</summary>
        Human = 1,

        /// <summary>The computer player (Lua AI, F16).</summary>
        Computer = 2,

        /// <summary>A level or tribe script (F15).</summary>
        Script = 3,

        /// <summary>The developer console.</summary>
        DevConsole = 4,

        /// <summary>A replay being played back (F4.7).</summary>
        Replay = 5,
    }
}
