using System;
using Populous.Simulation.Messages;

namespace Populous.UI.Messages
{
    /// <summary>
    /// The message icons' fall, a port of the original's "Newton's cradle": positions are 16.16 fractions of the screen height
    /// (y down, 0x10000 = the bottom), one step per original frame (<see cref="StepSeconds"/>). Icons are listed oldest
    /// (lowest) first; each lands on the icon below it (its real place, not a slot). A falling icon that lands faster than
    /// <see cref="RestSpeed16"/> hands its speed × bounce / 256 to the lowest icon of the touching chain below that is still
    /// above its floor and stops; only when there is none does it bounce back itself and ring the bounce sound. An icon going
    /// up that meets the one above hands its speed up the touching chain the same way. Gravity is added every frame, resting or
    /// not. A new icon starts at the screen's top at its kind's speed + 0…50 %. No allocation after the first frames.
    /// </summary>
    public sealed class MessageStack
    {
        /// <summary>The screen height in 16.16 (0x10000).</summary>
        public const int Screen16 = 0x10000;

        /// <summary>Speed gained a frame, 16.16 of the screen height (0x555 ≈ 10 px at 480).</summary>
        public const int Gravity16 = 0x555;

        /// <summary>Slower landings rest instead of bouncing or passing their speed (0x556).</summary>
        public const int RestSpeed16 = 0x556;

        /// <summary>Speed gained a frame, virtual px.</summary>
        public const float Gravity = Gravity16 * VirtualHeight / Screen16;

        /// <summary>Slower landings rest, virtual px a frame.</summary>
        public const float RestSpeed = RestSpeed16 * VirtualHeight / Screen16;

        /// <summary>The HUD's virtual height (the original's 480 lines).</summary>
        public const float VirtualHeight = 480f;

        /// <summary>One original frame, seconds (the original ran the HUD at the game's 30 frames).</summary>
        public const float StepSeconds = 1f / 30f;

        /// <summary>Icon width, virtual px (0.05 of 640).</summary>
        public const float Width = 32f;

        /// <summary>The screen's top, virtual px above its bottom: a new icon's top edge starts here.</summary>
        public const float Top = 480f;

        private Icon[] _icons = new Icon[MessageQueue.MaxMessages];
        private int _count;
        private int _seenVersion = -1;
        private float _carry;

        /// <summary>Icons, bottom first.</summary>
        public int Count => _count;

        /// <summary>True while an icon moves (the view rebuilds only then).</summary>
        public bool Moving { get; private set; }

        /// <summary>Icon <paramref name="index"/> (0 the bottom one, the oldest).</summary>
        public ref readonly Icon this[int index] => ref _icons[index];

        /// <summary>
        /// Matches the icons to <paramref name="queue"/> (new ones start at the top, gone ones are dropped, the rest keep their
        /// place) and advances the fall by <paramref name="seconds"/>; true when anything changed.
        /// </summary>
        public bool Update(MessageQueue queue, float seconds)
        {
            bool changed = false;
            if (queue != null && queue.Version != _seenVersion)
            {
                Sync(queue);
                _seenVersion = queue.Version;
                changed = true;
            }

            _carry = Math.Min(_carry + Math.Max(0f, seconds), StepSeconds * 8f);
            while (_carry >= StepSeconds)
            {
                _carry -= StepSeconds;
                changed |= Step();
            }

            return changed;
        }

        /// <summary>Icons made so far.</summary>
        public int Created { get; private set; }

        /// <summary>Bounces so far (each one rings the bounce sound: 1.5 0xe9).</summary>
        public int Bounced { get; private set; }

        /// <summary>One original frame of the fall (bottom icon first); true when an icon moved.</summary>
        public bool Step()
        {
            bool moved = false;
            for (int i = 0; i < _count; i++)
            {
                ref Icon icon = ref _icons[i];
                int before = icon.Y;
                icon.Y += icon.V;
                icon.Resting = false;
                if (icon.V < 0)
                {
                    // Going up: meets the icon above (its bottom edge).
                    if (i + 1 < _count && icon.Y <= _icons[i + 1].Y + _icons[i + 1].H)
                    {
                        icon.Y = _icons[i + 1].Y + _icons[i + 1].H;
                        if (icon.V > -RestSpeed16)
                        {
                            icon.V = 0;
                            icon.Resting = true;
                        }
                        else
                        {
                            // The top of the touching chain above takes the speed.
                            int a = i + 1;
                            while (a + 1 < _count && _icons[a].Y <= _icons[a + 1].Y + _icons[a + 1].H)
                            {
                                a++;
                            }

                            _icons[a].V = Scale(icon.V, icon.Bounce);
                            icon.V = 0;
                        }
                    }
                }
                else if (icon.V > 0)
                {
                    int floor = Floor(i);
                    if (floor <= icon.Y)
                    {
                        icon.Y = floor;
                        if (icon.V < RestSpeed16)
                        {
                            icon.V = 0;
                            icon.Resting = true;
                        }
                        else
                        {
                            // The lowest icon of the touching chain below that is still above its floor takes the speed.
                            int b = i - 1;
                            while (b >= 0 && Floor(b) <= _icons[b].Y)
                            {
                                b--;
                            }

                            if (b >= 0)
                            {
                                _icons[b].V = Scale(icon.V, icon.Bounce);
                                icon.V = 0;
                            }
                            else
                            {
                                icon.V = -Scale(icon.V, icon.Bounce);
                                icon.Bounces++;
                                Bounced++;
                            }
                        }
                    }
                }

                icon.V += Gravity16;
                moved |= icon.Y != before;
            }

            Moving = moved;
            return moved;
        }

        /// <summary>
        /// Matches the icons to <paramref name="queue"/> with every icon already at rest on the one below (a loaded game): no
        /// fall, no drop or bounce sound.
        /// </summary>
        public void Settle(MessageQueue queue)
        {
            _count = 0;
            int created = Created;
            if (queue != null)
            {
                Sync(queue);
                _seenVersion = queue.Version;
            }

            Created = created;
            for (int i = 0; i < _count; i++)
            {
                ref Icon icon = ref _icons[i];
                icon.Y = Floor(i);
                icon.V = 0;
                icon.Resting = true;
            }

            _carry = 0f;
            Moving = false;
        }

        /// <summary>The icon under <paramref name="x"/>, <paramref name="y"/> (virtual px from the stack's left and the bottom), or −1.</summary>
        public int HitTest(float x, float y)
        {
            if (x < 0f || x >= Width)
            {
                return -1;
            }

            for (int i = 0; i < _count; i++)
            {
                if (y >= _icons[i].Bottom && y < _icons[i].Bottom + _icons[i].Height)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>16.16 of the screen height of <paramref name="px"/> virtual px (the original <c>(h &lt;&lt; 16) /
        /// 480</c>).</summary>
        public static int To16(int px) => (px << 16) / 480;

        // The y of icon i's top when it sits on what is below it (the icon below, else the screen's bottom).
        private int Floor(int i) => (i > 0 ? _icons[i - 1].Y : Screen16) - _icons[i].H;

        // v × bounce / 256, rounded toward zero as the original's (x + (x >> 31 & 0xff)) >> 8.
        private static int Scale(int v, int bounce) => (int)(((long)v * bounce) / 256);

        private void Sync(MessageQueue queue)
        {
            // Both lists keep creation order, so one pass keeps the survivors and appends the new ones.
            int kept = 0;
            for (int i = 0; i < _count; i++)
            {
                if (queue.IndexOf(_icons[i].Serial) >= 0)
                {
                    _icons[kept++] = _icons[i];
                }
            }

            _count = kept;
            for (int q = 0; q < queue.Count; q++)
            {
                Message m = queue[q];
                if (Find(m.Serial) >= 0)
                {
                    continue;
                }

                if (_count == _icons.Length)
                {
                    Array.Resize(ref _icons, _icons.Length * 2);
                }

                var def = queue.Kinds[m.Kind];
                // Y 0, speed (s << 16) / 480 + random % half of it (ours: the same for a serial every run).
                int speed = To16(def.Speed);
                int extra = speed / 2 > 0 ? (int)(((uint)(m.Serial * 2654435761u) >> 8) % (uint)(speed / 2)) : 0;
                _icons[_count++] = new Icon
                {
                    Serial = m.Serial,
                    H = To16(def.Height),
                    Bounce = def.Bounce,
                    Y = 0,
                    V = speed + extra,
                };
                Created++;
            }
        }

        private int Find(int serial)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_icons[i].Serial == serial)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>One falling icon.</summary>
        public struct Icon
        {
            /// <summary>The message's serial.</summary>
            public int Serial;

            /// <summary>Top edge, 16.16 of the screen height from the top (y down).</summary>
            public int Y;

            /// <summary>Height, 16.16 of the screen height.</summary>
            public int H;

            /// <summary>Downward speed, 16.16 a frame (negative going up).</summary>
            public int V;

            /// <summary>Bounce, /256.</summary>
            public int Bounce;

            /// <summary>Landed slower than the rest speed this frame.</summary>
            public bool Resting;

            /// <summary>Bounces so far (tests).</summary>
            public int Bounces;

            /// <summary>Bottom edge, virtual px above the screen's bottom.</summary>
            public readonly float Bottom => (Screen16 - Y - H) * VirtualHeight / Screen16;

            /// <summary>Height, virtual px.</summary>
            public readonly float Height => H * VirtualHeight / Screen16;
        }
    }
}
