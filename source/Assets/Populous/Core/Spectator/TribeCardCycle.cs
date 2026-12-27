using System;
using Populous.Core.Identity;

namespace Populous.Spectator
{
    /// <summary>
    /// When the spectator's tribe card shows and whose it is (plan F19.7 P9): only while the director tours the bases, a
    /// card of the next tribe every <see cref="EveryMs"/> (the first <see cref="FirstMs"/> after the tour began), shown for
    /// <see cref="ShowMs"/>; leaving the tour hides it at once. Clock = the director's real ms.
    /// </summary>
    public sealed class TribeCardCycle
    {
        /// <summary>Ms from one card to the next.</summary>
        public const int EveryMs = 20000;

        /// <summary>Ms a card stays.</summary>
        public const int ShowMs = 8000;

        /// <summary>Ms of tour before the first card.</summary>
        public const int FirstMs = 4000;

        private long _next = long.MinValue;
        private bool _touring;
        private TribeId _last;

        /// <summary>The tribe shown, or neutral (no card).</summary>
        public TribeId Shown { get; private set; }

        /// <summary>When <see cref="Shown"/> came (director ms).</summary>
        public long ShownAt { get; private set; }

        /// <summary>
        /// Moves on to <paramref name="nowMs"/>: <paramref name="touring"/> = the director is in Tour; <paramref name="tribes"/>
        /// = the tribes that may have a card, in strip order. Returns <see cref="Shown"/>.
        /// </summary>
        public TribeId Update(long nowMs, bool touring, ReadOnlySpan<TribeId> tribes)
        {
            if (!touring)
            {
                _touring = false;
                Shown = TribeId.Neutral;
                return Shown;
            }

            if (!_touring)
            {
                _touring = true;
                _next = nowMs + FirstMs;
            }

            if (!Shown.IsNeutral && (nowMs - ShownAt >= ShowMs || !Contains(tribes, Shown)))
            {
                _next = ShownAt + EveryMs;
                Shown = TribeId.Neutral;
            }

            if (Shown.IsNeutral && nowMs >= _next && tribes.Length > 0)
            {
                Shown = After(tribes, _last);
                ShownAt = nowMs;
                _last = Shown;
            }

            return Shown;
        }

        /// <summary>Forgets the cycle (a new match).</summary>
        public void Reset()
        {
            _touring = false;
            _next = long.MinValue;
            _last = TribeId.Neutral;
            Shown = TribeId.Neutral;
        }

        private static bool Contains(ReadOnlySpan<TribeId> tribes, TribeId tribe)
        {
            for (int i = 0; i < tribes.Length; i++)
            {
                if (tribes[i] == tribe)
                {
                    return true;
                }
            }

            return false;
        }

        // The tribe after `last` in the list (the first when `last` is not there).
        private static TribeId After(ReadOnlySpan<TribeId> tribes, TribeId last)
        {
            for (int i = 0; i < tribes.Length; i++)
            {
                if (tribes[i] == last)
                {
                    return tribes[(i + 1) % tribes.Length];
                }
            }

            return tribes[0];
        }
    }
}
