using System;
using System.Collections.Generic;
using System.Threading;

namespace Populous.Conversion.Video
{
    /// <summary>
    /// Decodes a video's pictures ahead of time on a thread of its own, into a few buffers that go round. When the reader is ahead
    /// of it, it jumps to the picture that is due: each stands on its own.
    /// </summary>
    public sealed class MoviePictures : IDisposable
    {
        private const int Buffers = 4;

        private readonly OriginalMovie _movie;
        private readonly object _lock = new object();
        private readonly Stack<byte[]> _free = new Stack<byte[]>();
        private readonly Queue<(int Index, byte[] Picture)> _ready = new Queue<(int Index, byte[] Picture)>();
        private readonly Thread _thread;
        private byte[] _shown;
        private int _due;
        private bool _stop;
        private bool _ended;

        /// <summary>Starts decoding <paramref name="movie"/>, which nothing else may use until <see cref="Dispose"/>.</summary>
        public MoviePictures(OriginalMovie movie)
        {
            _movie = movie ?? throw new ArgumentNullException(nameof(movie));
            for (int i = 0; i < Buffers; i++)
            {
                _free.Push(new byte[movie.PictureBytes]);
            }

            _thread = new Thread(Run) { IsBackground = true, Name = "Video" };
            _thread.Start();
        }

        /// <summary>True once there is a picture to show, or none will come.</summary>
        public bool IsReady
        {
            get
            {
                lock (_lock)
                {
                    return _ready.Count > 0 || _ended;
                }
            }
        }

        /// <summary>
        /// The newest decoded picture up to <paramref name="index"/>, or null when there is none newer than the one given before.
        /// It is good until the next one is given.
        /// </summary>
        public byte[] Take(int index)
        {
            lock (_lock)
            {
                byte[] newest = null;
                while (_ready.Count > 0 && _ready.Peek().Index <= index)
                {
                    if (newest != null)
                    {
                        _free.Push(newest);
                    }

                    newest = _ready.Dequeue().Picture;
                }

                if (newest != null)
                {
                    if (_shown != null)
                    {
                        _free.Push(_shown);
                    }

                    _shown = newest;
                }

                _due = Math.Max(_due, index);
                Monitor.PulseAll(_lock);
                return newest;
            }
        }

        /// <summary>Stops the thread and waits for it: one picture at most.</summary>
        public void Dispose()
        {
            lock (_lock)
            {
                _stop = true;
                Monitor.PulseAll(_lock);
            }

            _thread.Join();
        }

        private void Run()
        {
            int next = 0;
            while (next < _movie.PictureCount)
            {
                byte[] picture;
                lock (_lock)
                {
                    while (_free.Count == 0 && !_stop)
                    {
                        Monitor.Wait(_lock);
                    }

                    if (_stop)
                    {
                        return;
                    }

                    picture = _free.Pop();
                    next = Math.Max(next, Math.Min(_due, _movie.PictureCount - 1));
                }

                bool whole = _movie.TryDecode(next, picture);
                lock (_lock)
                {
                    if (whole)
                    {
                        _ready.Enqueue((next, picture));
                    }
                    else
                    {
                        _free.Push(picture); // the one before stays on screen
                    }
                }

                next++;
            }

            lock (_lock)
            {
                _ended = true;
            }
        }
    }
}
