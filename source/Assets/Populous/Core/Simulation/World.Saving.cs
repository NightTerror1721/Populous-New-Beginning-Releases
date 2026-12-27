using System;
using Populous.Core.Randomness;
using Populous.Core.Serialization;
using Populous.Simulation.Saving;

namespace Populous.Simulation
{
    /// <summary>
    /// The world's part of a match save (plan F17.3 S.2): every store, by hand, field by field (no reflection, no raw memory).
    /// The order follows <see cref="AppendTo(ref Populous.Core.Hashing.StateHasher)"/>, then the stores the hash leaves out. A
    /// load builds the match as a new one first, then overwrites it with this. Older layouts are converted as they are read
    /// (<see cref="WorldLayout"/>).
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Layout version of the world part (<see cref="WorldLayout"/> lists them).</summary>
        internal const ushort SaveVersion = WorldLayout.Current;

        // Version 3 was written with three layouts (fields added on 2026-12-18 without a new number): newest first.
        private static readonly ushort[] Version3Layouts = { WorldLayout.Stall, WorldLayout.NavFailedCell, WorldLayout.ShorePoints };

        /// <summary>Writes the world's state.</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.BeginBlock("world", SaveVersion);
            writer.Add(Tick);
            writer.Add(Rate.TicksPerSecond);
            SimRandomState random = Rng.GetState();
            writer.Add(random.State);
            writer.Add(random.Increment);
            WriteContentIds(writer);
            Map.WriteState(writer);
            Entities.WriteState(writer);
            writer.Add(WildAtStart);
            WritePart(writer, "selection", Selection.WriteState);
            WritePart(writer, "navigation", Navigation.WriteState);
            WritePart(writer, "paths", Paths.WriteState);
            WritePart(writer, "waiting", Waiting.WriteState);
            WritePart(writer, "formations", Formations.WriteState);
            WritePart(writer, "orders", Orders.WriteState);
            WritePart(writer, "order-queues", OrderQueues.WriteState);
            WritePart(writer, "tree-regrowths", TreeRegrowths.WriteState);
            WritePart(writer, "wood-distributions", WoodDistributions.WriteState);
            WritePart(writer, "wood-searches", WoodSearches.WriteState);
            WritePart(writer, "debug-wood-consumers", DebugWoodConsumers.WriteState);
            WritePart(writer, "tribes", Tribes.WriteState);
            WritePart(writer, "footprints", Footprints.WriteState);
            WritePart(writer, "rosters", Rosters.WriteState);
            WritePart(writer, "sites", Sites.WriteState);
            WritePart(writer, "guard-groups", GuardGroups.WriteState);
            WritePart(writer, "scorched-land", ScorchedLand.WriteState);
            WritePart(writer, "effects", EffectServices.WriteState);
            WritePart(writer, "spells", Spells.WriteState);
            WritePart(writer, "shaman-life", ShamanLife.WriteState);
            WritePart(writer, "pending-casts", PendingCasts.WriteState);
            WritePart(writer, "projectiles", Projectiles.WriteState);
            WritePart(writer, "ignition", Ignition.WriteState);
            WritePart(writer, "falls", Falls.WriteState);
            WritePart(writer, "carries", Carries.WriteState);
            WritePart(writer, "faces", Faces.WriteState);
            WritePart(writer, "wrecks", Wrecks.WriteState);
            WritePart(writer, "hunters", Hunters.WriteState);
            WritePart(writer, "swarms", Swarms.WriteState);
            WritePart(writer, "atlantis", Atlantis.WriteState);
            WritePart(writer, "terrain-aftermath", TerrainAftermath.WriteState);
            WritePart(writer, "triggers", Triggers.WriteState);
            WritePart(writer, "site-bindings", SiteBindings.WriteState);
            WritePart(writer, "relations", Relations.WriteState);
            WritePart(writer, "fights", Fights.WriteState);
            WritePart(writer, "combat-stats", CombatStats.WriteState);
            WritePart(writer, "attackers", Attackers.WriteState);
            WritePart(writer, "spell-charging", SpellCharging.WriteState);
            WritePart(writer, "crew", Crew.WriteState);
            WritePart(writer, "forest", Forest.WriteState);
            WritePart(writer, "search-budget", SearchBudget.WriteState);
            WritePart(writer, "armageddon", Armageddon.WriteState);
            WritePart(writer, "visibility", Visibility.WriteState);
            if (Visibility.Memory != null)
            {
                WritePart(writer, "memory", Visibility.Memory.WriteState);
            }

            writer.EndBlock();
        }

        /// <summary>Overwrites the world with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            ushort version = reader.EnterBlock("world", WorldLayout.Oldest, SaveVersion);
            if (version == WorldLayout.WrittenWoodKeep)
            {
                reader.SetLayout(WorldLayout.WoodKeep);
            }

            if (version != WorldLayout.ShorePoints)
            {
                ReadBody(reader);
                return;
            }

            // Which of the three layouts of version 3: the wrong one misreads the units and fails a check of the blocks
            // inside (every block must be read to its end), so the first that reads cleanly is the save's.
            StateReaderMark start = reader.Mark();
            for (int i = 0; i < Version3Layouts.Length; i++)
            {
                reader.SetLayout(Version3Layouts[i]);
                try
                {
                    ReadBody(reader);
                    return;
                }
                catch (Exception) when (i < Version3Layouts.Length - 1)
                {
                    reader.Reset(start);
                }
            }
        }

        // The world block's fields, in the layout the reader says, then the conversions of older layouts.
        private void ReadBody(StateReader reader)
        {
            ushort layout = WorldLayout.Of(reader);
            Tick = reader.ReadLong();
            int ticksPerSecond = reader.ReadInt();
            if (ticksPerSecond != Rate.TicksPerSecond)
            {
                throw new StateFormatException("the save runs at " + ticksPerSecond + " ticks per second, the match at " + Rate.TicksPerSecond);
            }

            ulong state = reader.ReadULong();
            Rng.SetState(new SimRandomState(state, reader.ReadULong()));
            if (layout >= WorldLayout.ContentIds)
            {
                CheckContentIds(reader);
            }

            Map.ReadState(reader);
            Entities.ReadState(reader);
            WildAtStart = reader.ReadInt();
            ReadPart(reader, "selection", Selection.ReadState);
            ReadPart(reader, "navigation", Navigation.ReadState);
            ReadPart(reader, "paths", Paths.ReadState);
            ReadPart(reader, "waiting", Waiting.ReadState);
            ReadPart(reader, "formations", Formations.ReadState);
            ReadPart(reader, "orders", Orders.ReadState);
            ReadPart(reader, "order-queues", OrderQueues.ReadState);
            ReadPart(reader, "tree-regrowths", TreeRegrowths.ReadState);
            ReadPart(reader, "wood-distributions", WoodDistributions.ReadState);
            ReadPart(reader, "wood-searches", WoodSearches.ReadState);
            ReadPart(reader, "debug-wood-consumers", DebugWoodConsumers.ReadState);
            ReadPart(reader, "tribes", Tribes.ReadState);
            ReadPart(reader, "footprints", Footprints.ReadState);
            ReadPart(reader, "rosters", Rosters.ReadState);
            ReadPart(reader, "sites", Sites.ReadState);
            ReadPart(reader, "guard-groups", GuardGroups.ReadState);
            ReadPart(reader, "scorched-land", ScorchedLand.ReadState);
            ReadPart(reader, "effects", EffectServices.ReadState);
            ReadPart(reader, "spells", Spells.ReadState);
            ReadPart(reader, "shaman-life", ShamanLife.ReadState);
            ReadPart(reader, "pending-casts", PendingCasts.ReadState);
            ReadPart(reader, "projectiles", Projectiles.ReadState);
            ReadPart(reader, "ignition", Ignition.ReadState);
            ReadPart(reader, "falls", Falls.ReadState);
            ReadPart(reader, "carries", Carries.ReadState);
            ReadPart(reader, "faces", Faces.ReadState);
            ReadPart(reader, "wrecks", Wrecks.ReadState);
            ReadPart(reader, "hunters", Hunters.ReadState);
            ReadPart(reader, "swarms", Swarms.ReadState);
            ReadPart(reader, "atlantis", Atlantis.ReadState);
            ReadPart(reader, "terrain-aftermath", TerrainAftermath.ReadState);
            ReadPart(reader, "triggers", Triggers.ReadState);
            ReadPart(reader, "site-bindings", SiteBindings.ReadState);
            ReadPart(reader, "relations", Relations.ReadState);
            ReadPart(reader, "fights", Fights.ReadState);
            ReadPart(reader, "combat-stats", CombatStats.ReadState);
            ReadPart(reader, "attackers", Attackers.ReadState);
            ReadPart(reader, "spell-charging", SpellCharging.ReadState);
            ReadPart(reader, "crew", Crew.ReadState);
            ReadPart(reader, "forest", Forest.ReadState);
            ReadPart(reader, "search-budget", SearchBudget.ReadState);
            if (layout >= WorldLayout.Armageddon)
            {
                ReadPart(reader, "armageddon", Armageddon.ReadState);
            }
            else
            {
                Armageddon.End(); // a save from before the mode: it is off
            }

            if (layout >= WorldLayout.Visibility)
            {
                ReadPart(reader, "visibility", Visibility.ReadState);
            }
            else
            {
                // No fog before F13.12 (D9): everything counts as explored, so nothing the player saw turns black.
                Visibility.ConvertFromNoFog();
            }

            if (Visibility.Memory != null && layout >= WorldLayout.Memory)
            {
                ReadPart(reader, "memory", Visibility.Memory.ReadState);
            }
            else
            {
                Visibility.Memory?.ConvertFromNoMemory(this);
            }

            reader.LeaveBlock();
            if (layout < WorldLayout.ShorePoints)
            {
                // The shore points were not saved: find them again on the loaded terrain (the built match's are another map's).
                Navigation.Graph.Rebuild();
            }

            Worship.SiteCentring.Convert(this);
        }

        // The saved state refers to definitions by index. Content may add definitions at the end of a list (state sized by a
        // list reads the shorter saved part and keeps the built values for the new ones), but an index must keep its id:
        // a list reordered, renamed or shortened cannot be converted (older saves without the ids are read as a prefix).
        private void WriteContentIds(StateWriter writer)
        {
            ContentLists lists = Lists();
            writer.Add(lists.Count);
            for (int list = 0; list < lists.Count; list++)
            {
                writer.Add(lists.Name(list));
                int count = lists.Length(list);
                writer.Add(count);
                for (int i = 0; i < count; i++)
                {
                    writer.Add(lists.Id(list, i));
                }
            }
        }

        private void CheckContentIds(StateReader reader)
        {
            ContentLists lists = Lists();
            int saved = reader.ReadCount(256);
            for (int s = 0; s < saved; s++)
            {
                string name = reader.ReadString(64);
                int list = lists.IndexOf(name);
                int count = reader.ReadCount(Populous.Simulation.Entities.DefinitionIndex.MaxValue + 1);
                if (list >= 0 && count > lists.Length(list))
                {
                    throw new StateFormatException("the save has " + count + " " + name + ", this game's content " + lists.Length(list)
                        + ": some were removed, the save cannot be converted");
                }

                for (int i = 0; i < count; i++)
                {
                    string id = reader.ReadString(256);
                    if (list >= 0 && !string.Equals(id, lists.Id(list, i), StringComparison.Ordinal))
                    {
                        throw new StateFormatException("the save's " + name + " " + i + " is '" + id + "', this game's content has '"
                            + lists.Id(list, i) + "' there: reordered or renamed, the save cannot be converted");
                    }
                }
            }
        }

        private ContentLists Lists() => new ContentLists(Definitions.Source);

        // The lists of definitions the state indexes, by name.
        private readonly struct ContentLists
        {
            private static readonly string[] Names =
            {
                "units", "buildings", "spells", "scenery", "vehicles", "effects", "statuses", "projectiles", "deaths", "footprints",
                "movementProfiles",
            };

            private readonly Populous.Data.Definitions.GameDefinitions _source;

            public ContentLists(Populous.Data.Definitions.GameDefinitions source)
            {
                _source = source;
            }

            public int Count => Names.Length;

            public string Name(int list) => Names[list];

            public int IndexOf(string name) => Array.IndexOf(Names, name);

            public int Length(int list) => list switch
            {
                0 => _source.Units.Count,
                1 => _source.Buildings.Count,
                2 => _source.Spells.Count,
                3 => _source.Scenery.Count,
                4 => _source.Vehicles.Count,
                5 => _source.Effects.Count,
                6 => _source.Statuses.Count,
                7 => _source.Projectiles.Count,
                8 => _source.Deaths.Count,
                9 => _source.Footprints.Count,
                _ => _source.MovementProfiles.Count,
            };

            public string Id(int list, int index) => list switch
            {
                0 => _source.Units[index].Id,
                1 => _source.Buildings[index].Id,
                2 => _source.Spells[index].Id,
                3 => _source.Scenery[index].Id,
                4 => _source.Vehicles[index].Id,
                5 => _source.Effects[index].Id,
                6 => _source.Statuses[index].Id,
                7 => _source.Projectiles[index].Id,
                8 => _source.Deaths[index].Id,
                9 => _source.Footprints[index].Id,
                _ => _source.MovementProfiles[index].Id,
            };
        }

        // One block per store, so a bad save names the store it broke in.
        private static void WritePart(StateWriter writer, string name, System.Action<StateWriter> write)
        {
            writer.BeginBlock(name, 1);
            write(writer);
            writer.EndBlock();
        }

        private static void ReadPart(StateReader reader, string name, System.Action<StateReader> read)
        {
            reader.EnterBlock(name, 1);
            read(reader);
            reader.LeaveBlock();
        }
    }
}
