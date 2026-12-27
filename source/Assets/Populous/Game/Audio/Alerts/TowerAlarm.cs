using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Audio.Alerts
{
    /// <summary>
    /// The tower intruder alarm's state: one intruder at a time (a new one replaces it), 96 updates, rings once every 32
    /// updates of the game while no alarm sound is still playing, or at +0 / +4 / +8 / +12 of each 32 when the alarm cell is,
    /// at that update, in the sight of a tower held by a warrior; cleared when the intruder dies or hides. Pure.
    /// </summary>
    public sealed class TowerAlarm
    {
        /// <summary>Updates an alarm lasts (0x60).</summary>
        public const int Updates = 96;

        /// <summary>The ring period, updates.</summary>
        public const int Period = 32;

        /// <summary>The intruder (None when quiet).</summary>
        public EntityId Intruder { get; private set; } = EntityId.None;

        /// <summary>The intruder's cell when armed (the pan target of action 0x59).</summary>
        public CellCoord Cell { get; private set; }

        /// <summary>Updates left.</summary>
        public int Left { get; private set; }

        /// <summary>True while the alarm is on.</summary>
        public bool Active => !Intruder.IsNone;

        /// <summary>Arms for <paramref name="intruder"/>; the tracked intruder does not re-arm.</summary>
        public void Arm(EntityId intruder, CellCoord cell)
        {
            if (intruder.IsNone || intruder == Intruder)
            {
                return;
            }

            Intruder = intruder;
            Cell = cell;
            Left = Updates;
        }

        /// <summary>Clears the alarm (0xbf, or after a pan to it).</summary>
        public void Clear()
        {
            Intruder = EntityId.None;
            Left = 0;
        }

        /// <summary>True when update number <paramref name="update"/> is one of the four warrior-tower ring updates (+0, +4, +8, +12).</summary>
        public static bool WarriorPhase(long update)
        {
            int phase = (int)(update & (Period - 1));
            return phase == 0 || phase == 4 || phase == 8 || phase == 12;
        }

        /// <summary>
        /// One world update number <paramref name="update"/>: true when the alarm rings. <paramref name="intruderPresent"/>:
        /// the intruder is alive and not hidden (dead / inside states clear it). <paramref name="warriorSight"/>: the alarm
        /// cell is now in the sight of a tower held by a warrior (the caller may ask only on <see cref="WarriorPhase"/>
        /// updates). <paramref name="soundPlaying"/>: an alarm sound is still playing (the original sound record +9 of 0x23;
        /// mutes only the plain ring).
        /// </summary>
        public bool Update(long update, bool intruderPresent, bool warriorSight, bool soundPlaying)
        {
            if (!Active)
            {
                return false;
            }

            if (!intruderPresent || Left <= 0)
            {
                Clear();
                return false;
            }

            if (--Left <= 0)
            {
                Clear(); // The timer reaching 0 clears the alarm before the ring test
                return false;
            }

            if (warriorSight)
            {
                return WarriorPhase(update);
            }

            return (update & (Period - 1)) == 0 && !soundPlaying;
        }
    }
}
