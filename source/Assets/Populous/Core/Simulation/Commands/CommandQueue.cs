using System;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// The commands waiting for their tick, kept sorted by (tick, tribe, source, sequence), with their blobs in one
    /// byte arena. Records and arena are preallocated and only grow at insert time (outside the tick, logged by the
    /// caller). Inserting usually goes to the end (commands arrive in tick order), so it is O(1) in practice.
    /// </summary>
    public sealed class CommandQueue
    {
        private CommandRecord[] _records;
        private byte[] _blob;
        private byte[] _spare;
        private int _head;
        private int _count;
        private int _blobLength;

        /// <summary>A queue for <paramref name="initialCapacity"/> records and <paramref name="initialBlobBytes"/> of blobs.</summary>
        public CommandQueue(int initialCapacity, int initialBlobBytes)
        {
            if (initialCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "the capacity is at least 1");
            }

            if (initialBlobBytes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialBlobBytes), initialBlobBytes, "the arena size is not negative");
            }

            _records = new CommandRecord[initialCapacity];
            _blob = new byte[initialBlobBytes];
            _spare = new byte[initialBlobBytes];
        }

        /// <summary>Records waiting (not yet taken).</summary>
        public int Count => _count - _head;

        /// <summary>How many times the records or the arena had to grow.</summary>
        public int GrowCount { get; private set; }

        /// <summary>Adds <paramref name="record"/> in order; its blob offset and length are taken from <paramref name="blob"/>.</summary>
        public void Insert(in CommandRecord record, ReadOnlySpan<byte> blob)
        {
            int offset = 0;
            if (!blob.IsEmpty)
            {
                EnsureBlob(blob.Length);
                offset = _blobLength;
                blob.CopyTo(new Span<byte>(_blob, offset, blob.Length));
                _blobLength += blob.Length;
            }

            var stored = new CommandRecord(record.Tick, record.Origin, record.Sequence, record.Kind, record.Payload, offset, blob.Length);

            if (_count == _records.Length)
            {
                Array.Resize(ref _records, _records.Length * 2);
                GrowCount++;
            }

            // Insertion from the end, never before the records already taken this tick.
            int i = _count;
            while (i > _head && CommandRecord.Compare(_records[i - 1], stored) > 0)
            {
                _records[i] = _records[i - 1];
                i--;
            }

            _records[i] = stored;
            _count++;
        }

        /// <summary>Records due at or before <paramref name="tick"/>.</summary>
        public int CountDueAt(long tick)
        {
            int n = 0;
            for (int i = _head; i < _count && _records[i].Tick <= tick; i++)
            {
                n++;
            }

            return n;
        }

        /// <summary>
        /// Removes and returns the records due at or before <paramref name="tick"/>, in order. The span and their blobs
        /// stay valid until the next call to <see cref="TakeDue"/> (inserts during the tick go after them).
        /// </summary>
        public ReadOnlySpan<CommandRecord> TakeDue(long tick)
        {
            Compact();
            int n = CountDueAt(tick);
            var due = new ReadOnlySpan<CommandRecord>(_records, _head, n);
            _head += n;
            return due;
        }

        /// <summary>The records waiting, in order (saving and tests).</summary>
        internal ReadOnlySpan<CommandRecord> Pending => new ReadOnlySpan<CommandRecord>(_records, _head, _count - _head);

        /// <summary>
        /// Saves the records waiting with their blobs (plan F17.3). Kinds go by name so a save survives a change in the
        /// order handlers are registered.
        /// </summary>
        internal void WriteState(Populous.Core.Serialization.StateWriter writer, CommandRegistry registry)
        {
            writer.BeginBlock("commands", 1);
            writer.Add(_count - _head);
            for (int i = _head; i < _count; i++)
            {
                ref readonly CommandRecord record = ref _records[i];
                writer.Add(record.Tick);
                writer.Add(record.Origin.Tribe.Raw);
                writer.Add((byte)record.Origin.Source);
                writer.Add(record.Sequence);
                writer.Add(registry.NameOf(record.Kind));
                writer.Add(record.Payload.A);
                writer.Add(record.Payload.B);
                writer.Add(record.Payload.C);
                writer.Add(record.Payload.D);
                writer.AddBytes(Blob(record));
            }

            writer.EndBlock();
        }

        /// <summary>Replaces the queue with the records written by <see cref="WriteState"/>.</summary>
        internal void ReadState(Populous.Core.Serialization.StateReader reader, CommandRegistry registry)
        {
            reader.EnterBlock("commands", 1);
            _head = 0;
            _count = 0;
            _blobLength = 0;
            int count = reader.ReadCount(1 << 20);
            for (int i = 0; i < count; i++)
            {
                long tick = reader.ReadLong();
                var tribe = Populous.Core.Identity.TribeId.FromRaw(reader.ReadByte());
                var source = (CommandSource)reader.ReadByte();
                uint sequence = reader.ReadUInt();
                string name = reader.ReadString(256);
                if (!registry.TryGetKind(name, out CommandKind kind))
                {
                    throw new Populous.Core.Serialization.StateFormatException("unknown command '" + name + "' in the save");
                }

                var payload = new CommandPayload { A = reader.ReadLong(), B = reader.ReadLong(), C = reader.ReadLong(), D = reader.ReadLong() };
                ReadOnlySpan<byte> blob = reader.ReadBytes(1 << 16);
                Insert(new CommandRecord(tick, new CommandOrigin(tribe, source), sequence, kind, payload), blob);
            }

            reader.LeaveBlock();
        }

        /// <summary>Bytes of the arena in use (tests: compaction keeps only the blobs still waiting).</summary>
        public int BlobBytesInUse => _blobLength;

        /// <summary>The blob of a record returned by <see cref="TakeDue"/>.</summary>
        public ReadOnlySpan<byte> Blob(in CommandRecord record) =>
            record.BlobLength == 0 ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>(_blob, record.BlobOffset, record.BlobLength);

        // Drops the records taken last time and packs the blobs still waiting at the front of the arena, through the
        // spare arena of the same size (no allocation here: both grow together at insert time).
        private void Compact()
        {
            if (_head == 0)
            {
                return;
            }

            int remaining = _count - _head;
            Array.Copy(_records, _head, _records, 0, remaining);
            _head = 0;
            _count = remaining;
            int packed = 0;
            for (int i = 0; i < _count; i++)
            {
                CommandRecord record = _records[i];
                if (record.BlobLength > 0)
                {
                    Array.Copy(_blob, record.BlobOffset, _spare, packed, record.BlobLength);
                    _records[i] = record.WithBlobOffset(packed);
                    packed += record.BlobLength;
                }
            }

            (_blob, _spare) = (_spare, _blob);
            _blobLength = packed;
        }

        private void EnsureBlob(int extra)
        {
            if (_blobLength + extra <= _blob.Length)
            {
                return;
            }

            int size = _blob.Length < 64 ? 64 : _blob.Length;
            while (size < _blobLength + extra)
            {
                size *= 2;
            }

            Array.Resize(ref _blob, size);
            _spare = new byte[size];
            GrowCount++;
        }
    }
}
