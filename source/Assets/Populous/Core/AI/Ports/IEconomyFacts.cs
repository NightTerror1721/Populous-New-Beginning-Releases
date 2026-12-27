namespace Populous.AI.Ports
{
    /// <summary>What other managers read from the Economy manager.</summary>
    public interface IEconomyFacts
    {
        /// <summary>True while wildmen worth converting are known.</summary>
        bool KnowsWild { get; }

        /// <summary>
        /// True early (<c>convertEarly</c>) or after heavy losses: conversion comes first in the idle charge plan (strategy bible
        /// O1/M2: convert only early). Room in the huts alone does not count, so mana goes to training later on.
        /// </summary>
        bool NeedsPeople { get; }

        /// <summary>Own braves counted at the Economy manager's last think.</summary>
        int BravesTotal { get; }
    }
}
