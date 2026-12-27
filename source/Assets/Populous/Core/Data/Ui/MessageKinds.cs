using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>The message kinds (<c>Content/Ui/messages.json</c>, plan F13.7).</summary>
    public sealed class MessageKinds
    {
        private readonly MessageKindDef[] _kinds;
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>A catalogue of <paramref name="kinds"/> (ids unique).</summary>
        public MessageKinds(IReadOnlyList<MessageKindDef> kinds)
        {
            if (kinds == null)
            {
                throw new ArgumentNullException(nameof(kinds));
            }

            _kinds = new MessageKindDef[kinds.Count];
            for (int i = 0; i < _kinds.Length; i++)
            {
                _kinds[i] = kinds[i] ?? throw new ArgumentException("A null message kind.", nameof(kinds));
                if (_index.ContainsKey(_kinds[i].Id))
                {
                    throw new ArgumentException("Message kind \"" + _kinds[i].Id + "\" twice.", nameof(kinds));
                }

                _index[_kinds[i].Id] = i;
            }
        }

        /// <summary>Kinds.</summary>
        public int Count => _kinds.Length;

        /// <summary>Kind <paramref name="index"/>.</summary>
        public MessageKindDef this[int index] => _kinds[index];

        /// <summary>The index of <paramref name="id"/>, or −1.</summary>
        public int IndexOf(string id) => id != null && _index.TryGetValue(id, out int i) ? i : -1;

        /// <summary>The kind of fight group <paramref name="group"/> (−1 none).</summary>
        public int OfFightGroup(int group)
        {
            for (int i = 0; i < _kinds.Length; i++)
            {
                if (_kinds[i].FightGroup == group && group != 0)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
