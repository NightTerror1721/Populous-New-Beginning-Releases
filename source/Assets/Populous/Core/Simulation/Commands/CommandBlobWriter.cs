using System;
using System.Buffers.Binary;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// Writes a command's variable-length data (e.g. a selection of entity ids, F6) into a scratch span at submit time;
    /// the sink then copies it into the queue's arena. Little-endian. When the span is full the writer stops writing
    /// and reports <see cref="Overflowed"/>, and the command is refused.
    /// </summary>
    public ref struct CommandBlobWriter
    {
        private readonly Span<byte> _buffer;
        private int _length;
        private bool _overflowed;

        /// <summary>A writer over <paramref name="buffer"/>.</summary>
        public CommandBlobWriter(Span<byte> buffer)
        {
            _buffer = buffer;
            _length = 0;
            _overflowed = false;
        }

        /// <summary>Bytes written.</summary>
        public int Length => _length;

        /// <summary>True when something did not fit.</summary>
        public bool Overflowed => _overflowed;

        /// <summary>The bytes written.</summary>
        public ReadOnlySpan<byte> Written => _buffer.Slice(0, _length);

        /// <summary>Appends a 32-bit integer.</summary>
        public void WriteInt(int value)
        {
            if (Reserve(4, out Span<byte> target))
            {
                BinaryPrimitives.WriteInt32LittleEndian(target, value);
            }
        }

        /// <summary>Appends a 64-bit integer.</summary>
        public void WriteLong(long value)
        {
            if (Reserve(8, out Span<byte> target))
            {
                BinaryPrimitives.WriteInt64LittleEndian(target, value);
            }
        }

        private bool Reserve(int bytes, out Span<byte> target)
        {
            if (_overflowed || _length + bytes > _buffer.Length)
            {
                _overflowed = true;
                target = default;
                return false;
            }

            target = _buffer.Slice(_length, bytes);
            _length += bytes;
            return true;
        }
    }
}
