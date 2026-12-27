using System;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// A typed command: a small struct that writes itself into a <see cref="CommandPayload"/> (and, if it needs more,
    /// a blob) and reads itself back. Structs and generic constraints keep submitting and applying free of garbage.
    /// </summary>
    public interface ICommand
    {
        /// <summary>Writes the fields into <paramref name="payload"/> and, for variable-length data, <paramref name="blob"/>.</summary>
        void Write(ref CommandPayload payload, ref CommandBlobWriter blob);

        /// <summary>Reads the fields back (called on <c>default(T)</c>).</summary>
        void Read(in CommandPayload payload, ReadOnlySpan<byte> blob);
    }
}
