using System;

namespace Populous.Simulation.Messages
{
    /// <summary>
    /// When the located alerts of a <see cref="MessageQueue"/> came, for the one-shot arrival pulse on the scanner and the
    /// globe (plan F13.11.7c, E7). Presentation only: real milliseconds (integers), never part of the simulation or its hash; it lives here because both the HUD (UI) and the globe (Presentation) read it and they share only this assembly. The
    /// messages there when it first looks, or after <see cref="Reset"/> (a loaded game), do not pulse.
    /// </summary>
    public sealed class MessageArrivals
    {
        /// <summary>How long a pulse runs, real milliseconds.</summary>
        public const int PulseMs = 600;

        /// <summary>Pulses running at once (more replace the oldest).</summary>
        public const int Slots = 16;

        private readonly int[] _serial = new int[Slots];
        private readonly long[] _start = new long[Slots];
        private int _next;
        private int _highest = -1;
        private int _version = int.MinValue;
        private long _now;

        /// <summary>True while any pulse runs (as of the last <see cref="Update"/>).</summary>
        public bool Any { get; private set; }

        /// <summary>An alert the scanner and the globe ping: it has a place and its kind keeps it on zoom.</summary>
        public static bool Located(MessageQueue queue, in Message m) =>
            m.HasLocation && (queue.Kinds[m.Kind].Flags & Populous.Data.Ui.MessageFlags.ZoomKeeps) != 0;

        /// <summary>Forgets what was seen: the next <see cref="Update"/> takes the queue as it is, with no pulse.</summary>
        public void Reset()
        {
            _highest = -1;
            _version = int.MinValue;
            Array.Clear(_serial, 0, Slots);
            Any = false;
        }

        /// <summary>Once a frame: starts a pulse for each located alert posted since the last call.</summary>
        public void Update(MessageQueue queue, long nowMs)
        {
            _now = nowMs;
            if (queue != null && queue.Version != _version)
            {
                _version = queue.Version;
                int max = 0;
                for (int i = 0; i < queue.Count; i++)
                {
                    max = Math.Max(max, queue[i].Serial);
                }

                if (_highest >= 0 && max >= _highest)
                {
                    for (int i = 0; i < queue.Count; i++)
                    {
                        Message m = queue[i];
                        if (m.Serial > _highest && Located(queue, m))
                        {
                            _serial[_next] = m.Serial;
                            _start[_next] = nowMs;
                            _next = (_next + 1) % Slots;
                        }
                    }
                }

                _highest = max; // first look, or the serials went back (a load, a wrap): nothing new
            }

            bool any = false;
            for (int k = 0; k < Slots && !any; k++)
            {
                any = _serial[k] != 0 && _now - _start[k] < PulseMs;
            }

            Any = any;
        }

        /// <summary>How far <paramref name="serial"/>'s pulse has run, 0–999 per mille; −1 when it has none now.</summary>
        public int Progress(int serial)
        {
            for (int k = 0; serial != 0 && k < Slots; k++)
            {
                long t = _now - _start[k];
                if (_serial[k] == serial && t >= 0 && t < PulseMs)
                {
                    return (int)(t * 1000 / PulseMs);
                }
            }

            return -1;
        }
    }
}
