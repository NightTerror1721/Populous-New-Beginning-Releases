#nullable enable

using System;

namespace Populous.Scripting.Lua
{
    /// <summary>A Lua chunk failed to load or run. <see cref="Status"/> is the Lua status code.</summary>
    public sealed class LuaException : Exception
    {
        public int Status { get; }

        public LuaException(int status, string message) : base(message)
        {
            Status = status;
        }
    }
}
