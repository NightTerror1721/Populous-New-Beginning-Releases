namespace Populous.Core.Threading
{
    /// <summary>
    /// The work of one <see cref="WorkerPool.For"/> call: runs indices [start, end) of the range. Called from several threads at once
    /// on disjoint ranges, so it may write only what belongs to its own indices.
    /// </summary>
    public interface IParallelBody
    {
        /// <summary>Runs the indices from <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive).</summary>
        void Run(int start, int end);
    }
}
