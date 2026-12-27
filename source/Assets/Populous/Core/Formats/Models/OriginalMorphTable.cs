using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Models
{
    /// <summary>
    /// An <c>objects/morph0-k.dat</c> file (9,200 bytes: 25 slots of 0x170): per slot, the object it animates (+0, −1 or 0 =
    /// none), its keyframe count (+4), the keyframe objects (+8, s32 each) and each keyframe's steps (in the original: the
    /// keyframe spans steps + 1 frames, morphing toward the next, the last toward the first). The object's byte +7 names its
    /// slot.
    /// </summary>
    public sealed class OriginalMorphTable
    {
        /// <summary>Bytes of one slot.</summary>
        public const int SlotBytes = 0x170;

        /// <summary>Keyframes a slot holds at most.</summary>
        public const int MaxKeyframes = 20;

        private readonly List<Slot> _slots = new List<Slot>();

        /// <summary>One animated object.</summary>
        public sealed class Slot
        {
            internal Slot(int index, int model, int[] keyframes, int[] steps)
            {
                Index = index;
                Model = model;
                Keyframes = keyframes;
                Steps = steps;
            }

            /// <summary>Slot number (the object's byte +7).</summary>
            public int Index { get; }

            /// <summary>The object it animates.</summary>
            public int Model { get; }

            /// <summary>Keyframe objects.</summary>
            public IReadOnlyList<int> Keyframes { get; }

            /// <summary>The file's steps per keyframe (the keyframe spans steps + 1 frames).</summary>
            public IReadOnlyList<int> Steps { get; }
        }

        /// <summary>The used slots, in slot order.</summary>
        public IReadOnlyList<Slot> Slots => _slots;

        /// <summary>The slot animating <paramref name="model"/>, or null.</summary>
        public Slot Of(int model)
        {
            foreach (Slot slot in _slots)
            {
                if (slot.Model == model)
                {
                    return slot;
                }
            }

            return null;
        }

        /// <summary>Reads a morph file.</summary>
        /// <exception cref="OriginalFormatException">Not a whole number of slots, or a slot with more keyframes than fit.</exception>
        public static OriginalMorphTable Read(ReadOnlySpan<byte> file, string sourceName)
        {
            if (file.Length % SlotBytes != 0)
            {
                throw new OriginalFormatException(sourceName, 0, file.Length + " bytes is not a whole number of " + SlotBytes + "-byte slots");
            }

            var table = new OriginalMorphTable();
            var reader = new LittleEndianReader(file, sourceName);
            for (int s = 0; s < file.Length / SlotBytes; s++)
            {
                reader.Seek(s * SlotBytes);
                int model = reader.ReadInt32();
                int count = reader.ReadInt32();
                if (model <= 0 || count <= 0)
                {
                    continue;
                }

                if (count > MaxKeyframes)
                {
                    throw reader.ErrorAt(s * SlotBytes + 4, "slot " + s + " has " + count + " keyframes");
                }

                var keyframes = new int[count];
                var steps = new int[count];
                reader.Seek((s * SlotBytes) + 8);
                for (int k = 0; k < count; k++)
                {
                    keyframes[k] = reader.ReadInt32();
                }

                reader.Seek((s * SlotBytes) + 0x58);
                for (int k = 0; k < count; k++)
                {
                    steps[k] = reader.ReadInt32();
                }

                table._slots.Add(new Slot(s, model, keyframes, steps));
            }

            return table;
        }
    }
}
