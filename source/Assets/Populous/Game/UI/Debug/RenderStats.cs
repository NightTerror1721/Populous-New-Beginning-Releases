using System;
using Unity.Profiling;

namespace Populous.UI.Debug
{
    /// <summary>
    /// The drawing counters of the debug overlay: draw calls, SetPass calls, batches, managed memory allocated in the frame and
    /// the main and render threads' frame time, read from Unity's <see cref="ProfilerRecorder"/>s. The render and memory
    /// counters exist only in the editor and development builds; a counter that is missing prints "-". Reading them allocates
    /// nothing.
    /// </summary>
    public sealed class RenderStats : IDisposable
    {
        private const int TimeSamples = 15;

        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _gcAllocated;
        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;

        /// <summary>Starts the recorders.</summary>
        public RenderStats()
        {
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _gcAllocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time", TimeSamples);
            _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time", TimeSamples);
        }

        /// <summary>Appends the counters, two lines.</summary>
        public void Format(CharBuffer text)
        {
            text.Append("\nDraws ");
            Count(text, _drawCalls);
            text.Append("  SetPass ");
            Count(text, _setPassCalls);
            text.Append("  batches ");
            Count(text, _batches);
            text.Append("\nMain ");
            Milliseconds(text, _mainThread);
            text.Append(" ms  render ");
            Milliseconds(text, _renderThread);
            text.Append(" ms  GC ");
            Count(text, _gcAllocated);
            text.Append(" B/frame");
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _drawCalls.Dispose();
            _setPassCalls.Dispose();
            _batches.Dispose();
            _gcAllocated.Dispose();
            _mainThread.Dispose();
            _renderThread.Dispose();
        }

        private static void Count(CharBuffer text, ProfilerRecorder recorder)
        {
            if (recorder.Valid)
            {
                text.Append(recorder.LastValue);
            }
            else
            {
                text.Append('-');
            }
        }

        // The average of the last samples, nanoseconds printed as milliseconds.
        private static void Milliseconds(CharBuffer text, ProfilerRecorder recorder)
        {
            int count = recorder.Valid ? recorder.Count : 0;
            if (count == 0)
            {
                text.Append('-');
                return;
            }

            long sum = 0;
            for (int i = 0; i < count; i++)
            {
                sum += recorder.GetSample(i).Value;
            }

            text.AppendDecimal(sum / count / 1000, 3); // ns → µs, printed with 3 decimals as ms
        }
    }
}
