using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The tribe's wood account (plan F15.5b, design module <c>wood</c>): demand, stock, the stock band and the scarcity.
    /// The Wood manager keeps it; Construction (F15.6) and the Lua API read it.
    /// </summary>
    public sealed class WoodBudget : IStateHashable
    {
        /// <summary>Wood the tribe's open plans still lack (Construction's wish list joins it in F15.6).</summary>
        public int Demand { get; internal set; }

        /// <summary>Wood lying at the stock spot.</summary>
        public int Stock { get; internal set; }

        /// <summary>Trips the running stock and pile batches still owe.</summary>
        public int OnTheWay { get; internal set; }

        /// <summary>Trees within <c>woodRadius</c> of the base centre.</summary>
        public int TreesInReach { get; internal set; }

        /// <summary>Wood on those trees above <c>keepPerTree</c> (what can be cut without felling).</summary>
        public int Capital { get; internal set; }

        /// <summary>How much wood the tribe can reach.</summary>
        public WoodScarcity Scarcity { get; internal set; }

        /// <summary>Low mark: below it a stock batch starts.</summary>
        public int Low { get; internal set; }

        /// <summary>High mark: a batch fills up to it.</summary>
        public int High { get; internal set; }

        /// <summary>True once a stock spot is set.</summary>
        public bool HasStockSpot { get; internal set; }

        /// <summary>Where the reserve piles are dropped.</summary>
        public WorldCoord StockSpot { get; internal set; }

        /// <summary>AI turn of the last forecast.</summary>
        public long ForecastTurn { get; internal set; } = long.MinValue;

        /// <summary>How far from the base centre gatherers go, in cells: woodRadius or the build radius + 2, widened while wood is scarce.</summary>
        public int Reach { get; internal set; }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Reach);
            hasher.Add(Demand);
            hasher.Add(Stock);
            hasher.Add(OnTheWay);
            hasher.Add(TreesInReach);
            hasher.Add(Capital);
            hasher.Add((uint)Scarcity);
            hasher.Add(Low);
            hasher.Add(High);
            hasher.Add(HasStockSpot);
            hasher.Add(StockSpot.RawX);
            hasher.Add(StockSpot.RawZ);
            hasher.Add(ForecastTurn);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(Demand);
            writer.Add(Stock);
            writer.Add(OnTheWay);
            writer.Add(TreesInReach);
            writer.Add(Capital);
            writer.Add((byte)Scarcity);
            writer.Add(Low);
            writer.Add(High);
            writer.Add(HasStockSpot);
            writer.Add(StockSpot);
            writer.Add(ForecastTurn);
            writer.Add(Reach);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Demand = reader.ReadInt();
            Stock = reader.ReadInt();
            OnTheWay = reader.ReadInt();
            TreesInReach = reader.ReadInt();
            Capital = reader.ReadInt();
            Scarcity = (Populous.AI.Operations.WoodScarcity)reader.ReadByte();
            Low = reader.ReadInt();
            High = reader.ReadInt();
            HasStockSpot = reader.ReadBool();
            StockSpot = reader.ReadWorldCoord();
            ForecastTurn = reader.ReadLong();
            Reach = reader.ReadInt();
        }
    }
}
