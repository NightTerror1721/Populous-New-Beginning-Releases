using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Navigation data of <c>game.json</c> (version 4, plan F7): the layers in their order (the order decides ties and
    /// hashing) and the planner's limits. Later tasks of F7 add the request budgets.
    /// </summary>
    public sealed class NavigationRules : IEquatable<NavigationRules>
    {
        /// <summary>Default radius, in nodes around a shore goal, where a vessel may leave its hull clearance (plan F7, D14).</summary>
        public const int DefaultApproachRadiusNodes = 6;

        /// <summary>Default extra clearance, in nodes, that smoothing keeps from coasts and cliffs on top of the hull.</summary>
        public const int DefaultPathMargin = 1;

        /// <summary>Default most shore points per region-graph edge (plan F7, D6).</summary>
        public const int DefaultShorePointsPerEdge = 8;

        /// <summary>Default searches per tick, all layers together (plan F7.6).</summary>
        public const int DefaultSearchesPerTick = 8;

        /// <summary>Default nodes scanned per tick, all layers together.</summary>
        public const int DefaultExpansionsPerTick = 40000;

        /// <summary>Default nodes one search may scan (the original's step budget).</summary>
        public const int DefaultMaxExpansionsPerSearch = 65536;

        /// <summary>Default waypoints per stored path (the original keeps 23).</summary>
        public const int DefaultMaxWaypoints = 64;

        /// <summary>Default radius, in cells, within which a request's start may share a path (the original's 2).</summary>
        public const int DefaultShareStartRadiusCells = 2;

        /// <summary>Default failed requests remembered per layer (the original keeps 8).</summary>
        public const int DefaultFailedCacheEntries = 16;

        /// <summary>Default seconds a failed request is remembered.</summary>
        public const int DefaultFailedCacheSeconds = 2;

        /// <summary>Default legs a hierarchical answer refines before the mover asks again.</summary>
        public const int DefaultRefineAheadLegs = 8;

        private readonly NavLayerDefinition[] _layers;
        private readonly Dictionary<string, int> _indexById;

        /// <summary>The rules.</summary>
        /// <exception cref="ArgumentException">No layer, a null layer, an id listed twice or a negative limit.</exception>
        public NavigationRules(IReadOnlyList<NavLayerDefinition> layers, int approachRadiusNodes = DefaultApproachRadiusNodes,
            int pathMargin = DefaultPathMargin, int shorePointsPerEdge = DefaultShorePointsPerEdge, int searchesPerTick = DefaultSearchesPerTick,
            int expansionsPerTick = DefaultExpansionsPerTick, int maxExpansionsPerSearch = DefaultMaxExpansionsPerSearch,
            int maxWaypoints = DefaultMaxWaypoints, int shareStartRadiusCells = DefaultShareStartRadiusCells,
            int failedCacheEntries = DefaultFailedCacheEntries, int failedCacheSeconds = DefaultFailedCacheSeconds,
            int refineAheadLegs = DefaultRefineAheadLegs)
        {
            if (layers == null || layers.Count == 0)
            {
                throw new ArgumentException("navigation needs at least one layer");
            }

            _layers = new NavLayerDefinition[layers.Count];
            _indexById = new Dictionary<string, int>(layers.Count, StringComparer.Ordinal);
            for (int i = 0; i < _layers.Length; i++)
            {
                NavLayerDefinition layer = layers[i] ?? throw new ArgumentException("navigation layer " + i + " is null");
                if (_indexById.ContainsKey(layer.Id))
                {
                    throw new ArgumentException("navigation layer \"" + layer.Id + "\" is listed twice");
                }

                _indexById.Add(layer.Id, i);
                _layers[i] = layer;
            }

            ApproachRadiusNodes = DefinitionId.NotNegative(approachRadiusNodes, "navigation", "approachRadiusNodes");
            PathMargin = DefinitionId.NotNegative(pathMargin, "navigation", "pathMargin");
            if (shorePointsPerEdge < 1)
            {
                throw new ArgumentException("navigation: shorePointsPerEdge must be at least 1");
            }

            ShorePointsPerEdge = shorePointsPerEdge;
            SearchesPerTick = AtLeastOne(searchesPerTick, "searchesPerTick");
            ExpansionsPerTick = AtLeastOne(expansionsPerTick, "expansionsPerTick");
            MaxExpansionsPerSearch = AtLeastOne(maxExpansionsPerSearch, "maxExpansionsPerSearch");
            MaxWaypoints = AtLeastOne(maxWaypoints, "maxWaypoints");
            ShareStartRadiusCells = DefinitionId.NotNegative(shareStartRadiusCells, "navigation", "shareStartRadiusCells");
            FailedCacheEntries = AtLeastOne(failedCacheEntries, "failedCacheEntries");
            FailedCacheSeconds = DefinitionId.NotNegative(failedCacheSeconds, "navigation", "failedCacheSeconds");
            RefineAheadLegs = AtLeastOne(refineAheadLegs, "refineAheadLegs");
        }

        /// <summary>Searches per tick, all layers together.</summary>
        public int SearchesPerTick { get; }

        /// <summary>Nodes scanned per tick, all layers together (a search that started may finish over it).</summary>
        public int ExpansionsPerTick { get; }

        /// <summary>Nodes one search may scan before it gives up.</summary>
        public int MaxExpansionsPerSearch { get; }

        /// <summary>Waypoints per stored path.</summary>
        public int MaxWaypoints { get; }

        /// <summary>Radius in cells within which a request's start may reuse a path to the same goal.</summary>
        public int ShareStartRadiusCells { get; }

        /// <summary>Failed requests remembered per layer.</summary>
        public int FailedCacheEntries { get; }

        /// <summary>Seconds a failed request is remembered.</summary>
        public int FailedCacheSeconds { get; }

        /// <summary>Legs a hierarchical answer refines before the mover asks again.</summary>
        public int RefineAheadLegs { get; }

        private static int AtLeastOne(int value, string field)
        {
            if (value < 1)
            {
                throw new ArgumentException("navigation: " + field + " must be at least 1, got " + value);
            }

            return value;
        }

        /// <summary>The original's two layers: <c>land</c> (clearance 0, no-access respected) and <c>sea</c> (clearance 1, no-access ignored).</summary>
        public static NavigationRules Default { get; } = new NavigationRules(new[]
        {
            new NavLayerDefinition("land", NavMedium.Land, 0, true),
            new NavLayerDefinition("sea", NavMedium.Water, 1, false),
        });

        /// <summary>The game's layers: <see cref="Default"/> with routes over land by time (<see cref="NavSlopeCost.Walking"/>), an improvement on the original.</summary>
        public static NavigationRules Timed { get; } = new NavigationRules(new[]
        {
            new NavLayerDefinition("land", NavMedium.Land, 0, true, NavSlopeCost.Walking),
            new NavLayerDefinition("sea", NavMedium.Water, 1, false),
        });

        /// <summary>Layers in data order.</summary>
        public IReadOnlyList<NavLayerDefinition> Layers => _layers;

        /// <summary>Radius in nodes around a shore goal inside which a vessel's route may go below its hull clearance.</summary>
        public int ApproachRadiusNodes { get; }

        /// <summary>Extra clearance in nodes that smoothed legs keep on top of the layer's hull.</summary>
        public int PathMargin { get; }

        /// <summary>Most shore points kept per edge of the region graph.</summary>
        public int ShorePointsPerEdge { get; }

        /// <summary>Index of a layer, or −1.</summary>
        public int IndexOf(string id) => id != null && _indexById.TryGetValue(id, out int index) ? index : -1;

        /// <inheritdoc />
        public bool Equals(NavigationRules other)
        {
            if (other == null || other._layers.Length != _layers.Length || ApproachRadiusNodes != other.ApproachRadiusNodes
                || PathMargin != other.PathMargin || ShorePointsPerEdge != other.ShorePointsPerEdge
                || SearchesPerTick != other.SearchesPerTick || ExpansionsPerTick != other.ExpansionsPerTick
                || MaxExpansionsPerSearch != other.MaxExpansionsPerSearch || MaxWaypoints != other.MaxWaypoints
                || ShareStartRadiusCells != other.ShareStartRadiusCells || FailedCacheEntries != other.FailedCacheEntries
                || FailedCacheSeconds != other.FailedCacheSeconds || RefineAheadLegs != other.RefineAheadLegs)
            {
                return false;
            }

            for (int i = 0; i < _layers.Length; i++)
            {
                if (!_layers[i].Equals(other._layers[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as NavigationRules);

        /// <inheritdoc />
        public override int GetHashCode() => _layers.Length ^ (ApproachRadiusNodes << 4) ^ (PathMargin << 8);
    }
}
