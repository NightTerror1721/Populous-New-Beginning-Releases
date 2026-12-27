using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace Populous.Core.Threading
{
    /// <summary>
    /// A fixed set of worker threads for data-parallel loops (plan F18.1 P7): <see cref="For"/> splits a range into chunks that the
    /// caller and the workers take in turn, and returns when every chunk ran. The threads are created once and wait between calls;
    /// a call allocates nothing. The order in which chunks run is not fixed, so a body must write only what belongs to its own
    /// indices: then the result is the same for any thread count. An exception in a chunk is thrown again on the calling thread
    /// (the first one, if several). Not reentrant: one <see cref="For"/> at a time, from one thread.
    /// </summary>
    public sealed class WorkerPool : IDisposable
    {
        /// <summary>Most threads a pool may have, the caller included.</summary>
        public const int MaxThreads = 64;

        private readonly Thread[] _workers;
        private readonly SemaphoreSlim _start;
        private readonly ManualResetEventSlim _done = new ManualResetEventSlim(false);
        private IParallelBody _body;
        private int _count;
        private int _chunk;
        private int _nextChunk;
        private int _running;
        private Exception _error;
        private volatile bool _stopping;
        private bool _disposed;

        /// <summary>A pool of <paramref name="threads"/> threads in all (1 to <see cref="MaxThreads"/>): the caller and threads − 1 workers.</summary>
        public WorkerPool(int threads)
        {
            if (threads < 1 || threads > MaxThreads)
            {
                throw new ArgumentOutOfRangeException(nameof(threads), threads, "From 1 to " + MaxThreads + " threads.");
            }

            Threads = threads;
            _start = new SemaphoreSlim(0, threads);
            _workers = new Thread[threads - 1];
            for (int i = 0; i < _workers.Length; i++)
            {
                _workers[i] = new Thread(WorkerLoop) { IsBackground = true, Name = "Populous sim worker " + (i + 1) };
                _workers[i].Start();
            }
        }

        /// <summary>Threads that run a loop, the caller included.</summary>
        public int Threads { get; }

        /// <summary>
        /// Runs <paramref name="body"/> over [0, <paramref name="count"/>) in chunks of <paramref name="chunk"/> indices, on the caller
        /// and the workers; returns when all ran. One chunk or one thread: runs on the caller only.
        /// </summary>
        public void For(int count, int chunk, IParallelBody body)
        {
            if (body == null)
            {
                throw new ArgumentNullException(nameof(body));
            }

            if (chunk < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(chunk), chunk, "At least one index per chunk.");
            }

            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(WorkerPool));
            }

            if (count <= 0)
            {
                return;
            }

            int chunks = ((count - 1) / chunk) + 1;
            int helpers = Math.Min(_workers.Length, chunks - 1);
            if (helpers == 0)
            {
                body.Run(0, count);
                return;
            }

            if (_body != null)
            {
                throw new InvalidOperationException("WorkerPool.For is not reentrant.");
            }

            _body = body;
            _count = count;
            _chunk = chunk;
            _nextChunk = 0;
            _error = null;
            _running = helpers;
            _done.Reset();
            _start.Release(helpers);
            RunChunks();
            _done.Wait();
            _body = null;
            Exception error = _error;
            if (error != null)
            {
                _error = null;
                ExceptionDispatchInfo.Capture(error).Throw();
            }
        }

        /// <summary>Stops and joins the workers.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stopping = true;
            if (_workers.Length > 0)
            {
                _start.Release(_workers.Length);
            }

            foreach (Thread worker in _workers)
            {
                worker.Join();
            }

            _start.Dispose();
            _done.Dispose();
        }

        private void WorkerLoop()
        {
            while (true)
            {
                _start.Wait();
                if (_stopping)
                {
                    return;
                }

                try
                {
                    RunChunks();
                }
                finally
                {
                    // Even if something escapes the chunks' own catch, the caller is not left waiting.
                    if (Interlocked.Decrement(ref _running) == 0)
                    {
                        _done.Set();
                    }
                }
            }
        }

        // Takes chunks until none is left.
        private void RunChunks()
        {
            int count = _count;
            int chunk = _chunk;
            IParallelBody body = _body;
            while (true)
            {
                int index = Interlocked.Increment(ref _nextChunk) - 1;
                if (index >= ((count - 1) / chunk) + 1)
                {
                    return;
                }

                int start = index * chunk;
                try
                {
                    body.Run(start, Math.Min(count, start + chunk));
                }
                catch (Exception exception)
                {
                    Interlocked.CompareExchange(ref _error, exception, null);
                }
            }
        }
    }
}
