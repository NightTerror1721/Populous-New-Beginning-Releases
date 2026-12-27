using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Data.Timing;
using Populous.Data.Ui;

namespace Populous.Simulation.Messages
{
    /// <summary>
    /// The HUD messages: at most <see cref="MaxMessages"/>, oldest first; a kind's cap evicts that kind's oldest, a full queue
    /// its oldest deletable one. Lifetimes are authored in game turns (the original counts one a turn) and turned into ticks
    /// once with <see cref="SetPace"/>; ages count ticks (<see cref="Advance"/>), so they stop with the game. A zoomed message
    /// stays until the camera is more than <see cref="LeaveDistance"/> from its place, unless a zoom-to pan to it is running.
    /// Fight-group messages that die leave their place in a 16-slot cooldown for <see cref="CooldownTurns"/>. Deterministic, no
    /// allocation per update.
    /// </summary>
    public sealed class MessageQueue
    {
        /// <summary>Messages at most.</summary>
        public const int MaxMessages = 32;

        /// <summary>Cooldown slots.</summary>
        public const int CooldownSlots = 16;

        /// <summary>Game turns a cooldown slot lasts.</summary>
        public const int CooldownTurns = 200;

        /// <summary>World units the camera may move from a zoomed message's place before it is deleted (0xfff).</summary>
        public const int LeaveDistance = 0xfff;

        private readonly MessageKinds _kinds;
        private readonly List<Message> _messages = new List<Message>(MaxMessages);
        private readonly Cooldown[] _cooldown = new Cooldown[CooldownSlots];
        private readonly int[] _perKind;
        private int _nextSerial = 1;
        private TickConverter _pace;
        private bool _hasPace;

        /// <summary>A queue of <paramref name="kinds"/>.</summary>
        public MessageQueue(MessageKinds kinds)
        {
            _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            _perKind = new int[kinds.Count];
        }

        /// <summary>The kinds.</summary>
        public MessageKinds Kinds => _kinds;

        /// <summary>
        /// Converts game-turn lifetimes (kinds, posts, scripts, the cooldown) to ticks from now on with <paramref name="pace"/>
        /// (content time). Without it one turn is one update (tests).
        /// </summary>
        public void SetPace(TickConverter pace)
        {
            _pace = pace;
            _hasPace = true;
        }

        /// <summary>Updates (ticks) of <paramref name="turns"/> game turns.</summary>
        public int TicksOf(int turns) => _hasPace && turns > 0 ? _pace.DurationToTicks(turns) : Math.Max(0, turns);

        /// <summary>Messages, oldest first.</summary>
        public int Count => _messages.Count;

        /// <summary>Bumped on every add, delete or change: views redraw on a new value.</summary>
        public int Version { get; private set; }

        /// <summary>Message <paramref name="index"/> (0 the oldest).</summary>
        public Message this[int index] => _messages[index];

        /// <summary>Messages of kind <paramref name="kind"/>.</summary>
        public int CountOf(int kind) => kind >= 0 && kind < _perKind.Length ? _perKind[kind] : 0;

        /// <summary>The index of the message <paramref name="serial"/>, or −1.</summary>
        public int IndexOf(int serial)
        {
            for (int i = 0; i < _messages.Count; i++)
            {
                if (_messages[i].Serial == serial)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Makes a message of <paramref name="kind"/>; its serial, or 0 when the queue is full of undeletable ones.</summary>
        public int Post(int kind, in MessagePost post)
        {
            if (kind < 0 || kind >= _kinds.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "no such message kind");
            }

            MessageKindDef def = _kinds[kind];
            if (def.Cap > 0 && _perKind[kind] >= def.Cap)
            {
                RemoveAt(FirstOf(kind));
            }

            if (_messages.Count >= MaxMessages)
            {
                int oldest = FirstDeletable();
                if (oldest < 0)
                {
                    return 0;
                }

                RemoveAt(oldest);
            }

            MessageFlags flags = def.Flags & ~(MessageFlags.HasText | MessageFlags.HasLocation);
            if (post.TextId >= 0 || post.Text != null)
            {
                flags |= MessageFlags.HasText;
            }

            if (post.Location.HasValue)
            {
                flags |= MessageFlags.HasLocation;
            }

            int lifetime = def.Lifetime;
            if (post.Lifetime.HasValue && (def.PerSpell || (def.Flags & MessageFlags.LifetimeSettable) != 0))
            {
                lifetime = Math.Max(0, post.Lifetime.Value);
            }

            lifetime = TicksOf(lifetime);

            var message = new Message
            {
                Serial = _nextSerial++,
                Kind = kind,
                Flags = flags,
                Lifetime = lifetime,
                TextId = post.TextId,
                Text = post.Text,
                Location = post.Location ?? default,
                Spell = post.Spell,
                Tribe = post.Tribe,
                Args = post.Args != null ? (string[])post.Args.Clone() : null,
            };
            if (post.Location.HasValue && post.Camera.HasValue)
            {
                // setting the place also stores the camera now as the way back.
                message.ReturnCamera = post.Camera.Value;
                message.ReturnAngle = post.CameraAngle & 2047;
                message.HasReturn = true;
            }

            if (_nextSerial == int.MaxValue)
            {
                _nextSerial = 1;
            }

            _messages.Add(message);
            _perKind[kind]++;
            Version++;
            return message.Serial;
        }

        /// <summary>Sets the lifetime of <paramref name="serial"/>, game turns, when its kind allows it (scripts); false otherwise.</summary>
        public bool SetLifetime(int serial, int turns)
        {
            int i = IndexOf(serial);
            if (i < 0 || (_messages[i].Flags & MessageFlags.LifetimeSettable) == 0)
            {
                return false;
            }

            Message m = _messages[i];
            m.Lifetime = TicksOf(turns);
            _messages[i] = m;
            Version++;
            return true;
        }

        /// <summary>
        /// Ages every message by <paramref name="updates"/> world updates, deleting the expired ones, and runs the cooldown
        /// down (call only while the game runs).
        /// </summary>
        public void Advance(int updates = 1)
        {
            if (updates <= 0)
            {
                return;
            }

            for (int c = 0; c < _cooldown.Length; c++)
            {
                if (_cooldown[c].Left > 0)
                {
                    _cooldown[c].Left = Math.Max(0, _cooldown[c].Left - updates);
                }
            }

            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                Message m = _messages[i];
                m.Age += updates;
                _messages[i] = m;
                if (m.Lifetime > 0 && m.Age >= m.Lifetime)
                {
                    RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Deletes the zoomed messages more than <see cref="LeaveDistance"/> from <paramref name="camera"/>, except one whose
        /// cell a running zoom-to pan heads for (<paramref name="panTarget"/>).
        /// </summary>
        public void CameraAt(WorldCoord camera, in MapMetrics metrics, WorldCoord? panTarget = null)
        {
            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                Message m = _messages[i];
                if (m.Zoomed && m.HasLocation && !(panTarget.HasValue && SameCell(metrics, panTarget.Value, m.Location))
                    && UnitsSquared(metrics, camera, m.Location) > (long)LeaveDistance * LeaveDistance)
                {
                    RemoveAt(i);
                }
            }
        }

        /// <summary>Deletes <paramref name="serial"/>; false when it is not there.</summary>
        public bool Delete(int serial)
        {
            int i = IndexOf(serial);
            if (i < 0)
            {
                return false;
            }

            RemoveAt(i);
            return true;
        }

        /// <summary>Deletes every message and clears the cooldown.</summary>
        public void Clear()
        {
            _messages.Clear();
            Array.Clear(_perKind, 0, _perKind.Length);
            Array.Clear(_cooldown, 0, _cooldown.Length);
            Version++;
        }

        /// <summary>The queue as saved with a match (plan F13.11.7a): messages, cooldowns and the next serial.</summary>
        public MessageQueueSave Save()
        {
            var save = new MessageQueueSave { NextSerial = _nextSerial };
            foreach (Message m in _messages)
            {
                save.Messages.Add(new MessageQueueSave.Entry
                {
                    Serial = m.Serial,
                    Kind = _kinds[m.Kind].Id,
                    Flags = (int)m.Flags,
                    Zoomed = m.Zoomed,
                    Age = m.Age,
                    Lifetime = m.Lifetime,
                    TextId = m.TextId,
                    Text = m.Text,
                    X = m.Location.RawX,
                    Z = m.Location.RawZ,
                    HasReturn = m.HasReturn,
                    ReturnX = m.ReturnCamera.RawX,
                    ReturnZ = m.ReturnCamera.RawZ,
                    ReturnAngle = m.ReturnAngle,
                    Spell = m.Spell,
                    Tribe = m.Tribe.Raw,
                    Args = m.Args != null ? (string[])m.Args.Clone() : null,
                });
            }

            foreach (Cooldown c in _cooldown)
            {
                if (c.Left > 0)
                {
                    save.Cooldowns.Add(new MessageQueueSave.CooldownEntry { X = c.At.RawX, Z = c.At.RawZ, Left = c.Left });
                }
            }

            return save;
        }

        /// <summary>
        /// Replaces the queue with <paramref name="save"/>: a kind this game no longer has, a duplicate serial and anything
        /// past <see cref="MaxMessages"/> or a kind's cap are dropped; serials keep counting from the saved next one.
        /// </summary>
        public void Load(MessageQueueSave save)
        {
            Clear();
            if (save == null)
            {
                return;
            }

            int highest = 0;
            foreach (MessageQueueSave.Entry e in save.Messages)
            {
                int kind = _kinds.IndexOf(e.Kind);
                if (kind < 0 || _messages.Count >= MaxMessages || IndexOf(e.Serial) >= 0)
                {
                    continue;
                }

                MessageKindDef def = _kinds[kind];
                if (def.Cap > 0 && _perKind[kind] >= def.Cap)
                {
                    continue;
                }

                _messages.Add(new Message
                {
                    Serial = e.Serial,
                    Kind = kind,
                    // Behaviour comes from the kind (a save is untrusted); only whether it has a text and a place is the message's.
                    Flags = (def.Flags & ~(MessageFlags.HasText | MessageFlags.HasLocation))
                        | ((MessageFlags)e.Flags & (MessageFlags.HasText | MessageFlags.HasLocation)),
                    Zoomed = e.Zoomed,
                    Age = Math.Max(0, e.Age),
                    Lifetime = Math.Max(0, e.Lifetime),
                    TextId = e.TextId,
                    Text = e.Text,
                    Location = WorldCoord.FromRaw(e.X, e.Z),
                    HasReturn = e.HasReturn,
                    ReturnCamera = WorldCoord.FromRaw(e.ReturnX, e.ReturnZ),
                    ReturnAngle = e.ReturnAngle & 2047,
                    Spell = e.Spell,
                    Tribe = e.Tribe >= 0 && e.Tribe <= Populous.Core.Identity.TribeId.MaxTribes
                        ? Populous.Core.Identity.TribeId.FromRaw(e.Tribe) : Populous.Core.Identity.TribeId.Neutral,
                    Args = e.Args != null ? (string[])e.Args.Clone() : null,
                });
                _perKind[kind]++;
                highest = Math.Max(highest, e.Serial);
            }

            for (int i = 0; i < save.Cooldowns.Count && i < CooldownSlots; i++)
            {
                MessageQueueSave.CooldownEntry c = save.Cooldowns[i];
                _cooldown[i] = new Cooldown { At = WorldCoord.FromRaw(c.X, c.Z), Left = Math.Max(0, c.Left) };
            }

            _nextSerial = Math.Max(Math.Max(1, save.NextSerial), highest + 1);
            if (_nextSerial == int.MaxValue)
            {
                _nextSerial = 1;
            }

            Version++;
        }

        /// <summary>
        /// A click on <paramref name="serial"/>: left opens its text and / or zooms; right returns when zoomed, else zooms and
        /// / or opens its text; Shift + right deletes a deletable one (opening its text when the kind says so). A zoom is
        /// recorded here (<see cref="Zoomed"/>); the caller moves the camera.
        /// </summary>
        /// <param name="camera">The camera's place now (the return point of a zoom when the message has none yet).</param>
        /// <param name="angle">The camera's heading now.</param>
        public MessageClickResult Click(int serial, MessageButton button, bool shift, WorldCoord camera, int angle)
        {
            int i = IndexOf(serial);
            if (i < 0)
            {
                return MessageClickResult.None;
            }

            Message m = _messages[i];
            var result = MessageClickResult.None;
            if (button == MessageButton.Left)
            {
                if (m.HasText)
                {
                    result |= MessageClickResult.OpenText;
                }

                if ((m.Flags & MessageFlags.LeftZooms) != 0 && m.HasLocation)
                {
                    result |= MessageClickResult.Zoom;
                }
            }
            else if (shift)
            {
                if ((m.Flags & MessageFlags.ShiftRightOpensText) != 0 && m.HasText)
                {
                    result |= MessageClickResult.OpenText;
                }

                if ((m.Flags & MessageFlags.Deletable) != 0)
                {
                    RemoveAt(i);
                    return result | MessageClickResult.Deleted;
                }
            }
            else if (m.Zoomed)
            {
                result |= MessageClickResult.Return;
            }
            else
            {
                if ((m.Flags & MessageFlags.RightZooms) != 0 && m.HasLocation)
                {
                    result |= MessageClickResult.Zoom;
                }

                if ((m.Flags & MessageFlags.RightOpensText) != 0 && m.HasText)
                {
                    result |= MessageClickResult.OpenText;
                }
            }

            if ((result & MessageClickResult.Zoom) != 0)
            {
                result |= Zoomed(serial, camera, angle);
            }

            return result;
        }

        /// <summary>
        /// Records a zoom to <paramref name="serial"/>'s place from <paramref name="camera"/>: a kind that keeps it marks it
        /// zoomed (a right click returns, leaving deletes it; the way back is the camera when it was made, else this one);
        /// otherwise one deleted after a zoom goes. No return-zoom message is made: the original never creates kind 7.
        /// <see cref="MessageClickResult.Deleted"/> when it went.
        /// </summary>
        public MessageClickResult Zoomed(int serial, WorldCoord camera, int angle)
        {
            int i = IndexOf(serial);
            if (i < 0)
            {
                return MessageClickResult.None;
            }

            Message m = _messages[i];
            if ((m.Flags & MessageFlags.ZoomKeeps) != 0)
            {
                m.Zoomed = true;
                if (!m.HasReturn)
                {
                    m.ReturnCamera = camera;
                    m.ReturnAngle = angle & 2047;
                    m.HasReturn = true;
                }

                _messages[i] = m;
                Version++;
                return MessageClickResult.None;
            }

            if ((m.Flags & MessageFlags.DeleteAfterZoom) != 0)
            {
                RemoveAt(i);
                return MessageClickResult.Deleted;
            }

            return MessageClickResult.None;
        }

        /// <summary>
        /// True when a fight-group message lies within <paramref name="halfCells2"/> (half-cell distance², whole cells) of
        /// <paramref name="at"/>, or the cooldown still holds a place there.
        /// </summary>
        public bool NearFightAlert(int kind, WorldCoord at, in MapMetrics metrics, int halfCells2)
        {
            for (int i = 0; i < _messages.Count; i++)
            {
                Message m = _messages[i];
                if (m.Kind == kind && m.HasLocation && metrics.HalfCellDistanceSquared(m.Location, at, true) <= halfCells2)
                {
                    return true;
                }
            }

            for (int c = 0; c < _cooldown.Length; c++)
            {
                if (_cooldown[c].Left > 0 && metrics.HalfCellDistanceSquared(_cooldown[c].At, at, true) <= halfCells2)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Cooldown slots in use.</summary>
        public int CooldownCount
        {
            get
            {
                int n = 0;
                for (int c = 0; c < _cooldown.Length; c++)
                {
                    n += _cooldown[c].Left > 0 ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>True when both places are in the same cell.</summary>
        public static bool SameCell(in MapMetrics metrics, WorldCoord a, WorldCoord b) =>
            metrics.CellOf(a) == metrics.CellOf(b);

        /// <summary>World units² between two places (wrapped).</summary>
        public static long UnitsSquared(in MapMetrics metrics, WorldCoord a, WorldCoord b) =>
            metrics.DistanceSquaredRaw(a, b) >> (2 * WorldCoord.SubUnitBits);

        private int FirstOf(int kind)
        {
            for (int i = 0; i < _messages.Count; i++)
            {
                if (_messages[i].Kind == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        private int FirstDeletable()
        {
            for (int i = 0; i < _messages.Count; i++)
            {
                if ((_messages[i].Flags & MessageFlags.Deletable) != 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private void RemoveAt(int index)
        {
            Message m = _messages[index];
            _messages.RemoveAt(index);
            _perKind[m.Kind]--;
            if (_kinds[m.Kind].FightGroup != 0 && m.HasLocation)
            {
                // The dead alert's place blocks a new one there for a while: the free slot, else the one nearest its end.
                int slot = 0;
                for (int c = 0; c < _cooldown.Length; c++)
                {
                    if (_cooldown[c].Left < _cooldown[slot].Left)
                    {
                        slot = c;
                    }
                }

                _cooldown[slot] = new Cooldown { At = m.Location, Left = TicksOf(CooldownTurns) };
            }

            Version++;
        }

        private struct Cooldown
        {
            public WorldCoord At;
            public int Left;
        }
    }
}
