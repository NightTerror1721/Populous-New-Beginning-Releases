using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Populous.Conversion.Pack;
using Populous.Formats.Binary;

namespace Populous.Conversion.Install
{
    /// <summary>
    /// One import of the player's copy, on another thread; the screen looks at <see cref="Progress"/> and <see cref="IsDone"/>.
    /// Until it ends well, the pack that was there stays.
    /// </summary>
    public sealed class OriginalImport : IProgress<PackProgress>
    {
        // ERROR_DISK_FULL and ERROR_HANDLE_DISK_FULL, and ENOSPC, as .NET and Mono give them.
        private const int DiskFull = unchecked((int)0x80070070);
        private const int HandleDiskFull = unchecked((int)0x80070027);
        private const int NoSpaceLeft = 28;

        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private readonly object _lock = new object();
        private readonly ConversionSources _sources;
        private readonly Task _task;
        private PackProgress _progress;

        private OriginalImport(PackBuilder builder, string root, InstallCopy copy, GameSupplement supplement)
        {
            _sources = new ConversionSources(new OriginalFolder(copy.Folder), supplement);
            _task = Task.Run(() => builder.Build(root, _sources, copy.Source, _cancel.Token, this, everything: true), _cancel.Token);
        }

        /// <summary>Starts making the whole pack of <paramref name="copy"/> under <paramref name="root"/>, whatever is there.</summary>
        public static OriginalImport Start(PackBuilder builder, string root, InstallCopy copy, GameSupplement supplement) =>
            new OriginalImport(builder ?? throw new ArgumentNullException(nameof(builder)), root ?? throw new ArgumentNullException(nameof(root)),
                copy ?? throw new ArgumentNullException(nameof(copy)), supplement);

        /// <summary>How far it is.</summary>
        public PackProgress Progress
        {
            get
            {
                lock (_lock)
                {
                    return _progress;
                }
            }
        }

        /// <summary>True when it ended, well or not.</summary>
        public bool IsDone => _task.IsCompleted;

        /// <summary>True when it ended because of <see cref="Cancel"/>.</summary>
        public bool IsCancelled => _task.IsCanceled;

        /// <summary>What stopped it, or null.</summary>
        public Exception Error => IsDone ? _task.Exception?.GetBaseException() : null;

        /// <summary>The kind of <see cref="Error"/>.</summary>
        public ImportFailure Failure => FailureOf(Error);

        /// <summary>What the copy lacked and was made up for, for the log. Only when done.</summary>
        public IReadOnlyList<string> Notes => IsDone ? _sources.Notes : Array.Empty<string>();

        /// <summary>Asks it to stop; it does at the next picture or family.</summary>
        public void Cancel() => _cancel.Cancel();

        /// <summary>Waits for its end, however it ends.</summary>
        public void Wait() => ((IAsyncResult)_task).AsyncWaitHandle.WaitOne();

        void IProgress<PackProgress>.Report(PackProgress value)
        {
            lock (_lock)
            {
                _progress = value;
            }
        }

        /// <summary>What the player can do about <paramref name="error"/>.</summary>
        internal static ImportFailure FailureOf(Exception error)
        {
            switch (error)
            {
                case null:
                    return ImportFailure.None;
                case OriginalFileMissingException _:
                    return ImportFailure.MissingFile;
                case OriginalFormatException _:
                    return ImportFailure.DamagedFile;
                case UnauthorizedAccessException _:
                    return ImportFailure.NoAccess;
                case IOException io:
                    return IsDiskFull(io) ? ImportFailure.DiskFull : ImportFailure.NoAccess;
                default:
                    return ImportFailure.Unexpected;
            }
        }

        private static bool IsDiskFull(IOException error) =>
            error.HResult == DiskFull || error.HResult == HandleDiskFull || error.HResult == NoSpaceLeft;
    }
}
