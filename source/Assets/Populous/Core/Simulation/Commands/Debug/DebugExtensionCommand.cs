using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Cheat ("debug.extension"): an operation on a match extension (the computer AI, later the Lua host), so the developer
    /// console changes an extension's state through a recorded command like any other cheat (first-release plan, PR A).
    /// <see cref="Target"/> names the extension's registered target, <see cref="Op"/> its operation, the rest are its arguments.
    /// </summary>
    public struct DebugExtensionCommand : ICommand
    {
        /// <summary>Target id, as registered with <see cref="ExtensionDebugTargets.Register"/>.</summary>
        public ushort Target;

        /// <summary>The target's operation.</summary>
        public ushort Op;

        /// <summary>The tribe it is about (Neutral when none).</summary>
        public TribeId Tribe;

        /// <summary>First argument.</summary>
        public long Arg0;

        /// <summary>Second argument.</summary>
        public long Arg1;

        /// <summary>Third argument.</summary>
        public long Arg2;

        /// <summary>A command.</summary>
        public DebugExtensionCommand(ushort target, ushort op, TribeId tribe, long arg0 = 0, long arg1 = 0, long arg2 = 0)
        {
            Target = target;
            Op = op;
            Tribe = tribe;
            Arg0 = arg0;
            Arg1 = arg1;
            Arg2 = arg2;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Target | ((long)Op << 16) | ((long)Tribe.Raw << 32);
            payload.B = Arg0;
            payload.C = Arg1;
            payload.D = Arg2;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = unchecked((ushort)payload.A);
            Op = unchecked((ushort)(payload.A >> 16));
            int tribe = unchecked((int)((payload.A >> 32) & 0xff));
            Tribe = tribe <= TribeId.MaxTribes ? TribeId.FromRaw(tribe) : TribeId.Neutral;
            Arg0 = payload.B;
            Arg1 = payload.C;
            Arg2 = payload.D;
        }
    }
}
