using System;

namespace Populous.Core.Serialization
{
    /// <summary>A saved state that cannot be read: truncated, out of range or from another layout (plan F17.3 S.1).</summary>
    public sealed class StateFormatException : Exception
    {
        /// <summary>Creates the exception with its reason.</summary>
        public StateFormatException(string message) : base(message)
        {
        }
    }
}
