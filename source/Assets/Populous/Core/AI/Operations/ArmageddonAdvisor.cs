using System;
using Populous.AI.Knowledge;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Forecasts an Armageddon cast now (plan F11.5.10, D15): the muster as <c>ArmageddonStarter</c> would build it (every alive
    /// person of a standing tribe, in buildings and vehicles too, plus the people each building gives, scaled so the largest
    /// army fits the cap; each tribe its shaman), each army worth the Valuation of its people, allies one side. The fight
    /// follows Lanchester's square law: a side's power is its worth squared, its chance to be the last one standing its power
    /// over every side's power. With random armies every tribe is worth the same. The world's census of people and buildings
    /// is what a player reads on the tribes' population panel. Pure: no state between calls; allocates once.
    /// </summary>
    public sealed class ArmageddonAdvisor
    {
        private const int Fraction = 12; // the muster's 12-bit scale (ArmageddonStarter)
        private const int Tribes = TribeId.MaxTribes + 1;

        private readonly long[] _counts;
        private readonly long[] _worth = new long[Tribes];
        private readonly int[] _side = new int[Tribes];
        private readonly long[] _sideWorth = new long[Tribes];
        private readonly int _units;
        private int[] _giveUnit;
        private int[] _giveCount;
        private int _shamanUnit = -2;

        /// <summary>For a content with <paramref name="unitCount"/> unit definitions.</summary>
        public ArmageddonAdvisor(int unitCount)
        {
            _units = Math.Max(1, unitCount);
            _counts = new long[Tribes * _units];
        }

        /// <summary>
        /// The chance, in percent, that <paramref name="tribe"/>'s side is the last one standing if Armageddon started now;
        /// −1 when it would not start (fewer than its minimum tribes standing, the tribe out, or the mode on already).
        /// </summary>
        public int WinChance(IWorldView view, TribeId tribe, Valuation valuation, AiContentIndex content)
        {
            if (view == null || valuation == null || content == null)
            {
                throw new ArgumentNullException(view == null ? nameof(view) : valuation == null ? nameof(valuation) : nameof(content));
            }

            ArmageddonRules rules = view.Definitions.Source.Armageddon;
            int standing = 0;
            for (int raw = 1; raw < Tribes; raw++)
            {
                standing += view.Tribes.IsStanding(TribeId.FromRaw(raw)) ? 1 : 0;
            }

            if (view.Armageddon.IsActive || !view.Tribes.IsStanding(tribe) || standing < Math.Max(2, rules.MinTribes))
            {
                return -1;
            }

            Array.Clear(_worth, 0, Tribes);
            if (view.ArmageddonRandomArmies)
            {
                for (int raw = 1; raw < Tribes; raw++)
                {
                    _worth[raw] = view.Tribes.IsStanding(TribeId.FromRaw(raw)) ? 1 << 16 : 0; // equal, and past Chance's /64
                }
            }
            else
            {
                Tally(view, rules);
                Worth(view, rules, valuation, content, standing);
            }

            return Chance(view, tribe);
        }

        // People by tribe and kind, as ClearPeople and ClearBuildings count them.
        private void Tally(IWorldView view, ArmageddonRules rules)
        {
            MatchDefinitions definitions = view.Definitions;
            Resolve(definitions, rules);
            Array.Clear(_counts, 0, _counts.Length);
            EntityPoolView<UnitData> units = view.Entities.Units;
            Simulation.Pieces.PieceContent pieces = definitions.Content;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner.IsNeutral || unit.Life != UnitLife.Alive || unit.Statuses.Has(StatusModifierKind.Ghost)
                    || (pieces != null && pieces.IsSoul(in unit)) || !view.Tribes.IsStanding(unit.Owner))
                {
                    continue;
                }

                UnitRole role = definitions.Unit(unit.Definition).Role;
                int kind = unit.Definition.Value;
                if (role != UnitRole.Wild && role != UnitRole.AngelOfDeath && role != UnitRole.Creature && role != UnitRole.Shaman && kind < _units)
                {
                    _counts[(unit.Owner.Raw * _units) + kind]++;
                }
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                int def = building.Definition.Value;
                if (building.Phase == BuildingPhase.Plan || building.Owner.IsNeutral || def >= _giveCount.Length || _giveCount[def] <= 0
                    || !view.Tribes.IsStanding(building.Owner))
                {
                    continue;
                }

                _counts[(building.Owner.Raw * _units) + _giveUnit[def]] += _giveCount[def];
            }
        }

        private void Worth(IWorldView view, ArmageddonRules rules, Valuation valuation, AiContentIndex content, int standing)
        {
            int cap = rules.MaxPerTribe;
            if (rules.MaxTotal > 0)
            {
                cap = Math.Min(cap, Math.Max(1, rules.MaxTotal / standing));
            }

            long largest = 1;
            for (int raw = 1; raw < Tribes; raw++)
            {
                long total = 0;
                for (int k = 0; k < _units; k++)
                {
                    total += _counts[(raw * _units) + k];
                }

                largest = Math.Max(largest, total);
            }

            long scale = largest > cap ? ((long)cap << Fraction) / largest : 1L << Fraction;
            long shaman = Math.Max(1, valuation.UnitValue(ShamanUnit(content)));
            for (int raw = 1; raw < Tribes; raw++)
            {
                if (!view.Tribes.IsStanding(TribeId.FromRaw(raw)))
                {
                    continue;
                }

                long worth = shaman; // every tribe in gets its shaman back at the site
                for (int k = 0; k < _units; k++)
                {
                    long n = _counts[(raw * _units) + k];
                    if (n > 0)
                    {
                        worth += Math.Max(1L, (n * scale) >> Fraction) * Math.Max(1, valuation.UnitValue(k));
                    }
                }

                _worth[raw] = worth;
            }
        }

        // Allies (both ways) make one side; power = worth squared; the tribe's side's share of all power, in percent.
        private int Chance(IWorldView view, TribeId tribe)
        {
            for (int raw = 0; raw < Tribes; raw++)
            {
                _side[raw] = raw;
                _sideWorth[raw] = 0;
            }

            for (int a = 1; a < Tribes; a++)
            {
                if (_worth[a] <= 0)
                {
                    continue;
                }

                for (int b = 1; b < a; b++)
                {
                    TribeId ta = TribeId.FromRaw(a);
                    TribeId tb = TribeId.FromRaw(b);
                    if (_worth[b] > 0 && view.Relations.IsAllied(ta, tb) && view.Relations.IsAllied(tb, ta))
                    {
                        _side[a] = _side[b];
                        break;
                    }
                }

                _sideWorth[_side[a]] += _worth[a];
            }

            long all = 0;
            for (int s = 1; s < Tribes; s++)
            {
                long w = _sideWorth[s] / 64; // keeps the squares in range (8 sides of ~2.1M worth)
                all += w * w;
            }

            long ours = _sideWorth[_side[tribe.Raw]] / 64;
            ours *= ours;
            return all <= 0 ? 0 : (int)(ours * 100 / all);
        }

        private void Resolve(MatchDefinitions definitions, ArmageddonRules rules)
        {
            if (_giveCount != null)
            {
                return;
            }

            _giveUnit = new int[definitions.BuildingCount];
            _giveCount = new int[definitions.BuildingCount];
            for (int i = 0; i < rules.BuildingPeople.Count; i++)
            {
                ArmageddonPeople p = rules.BuildingPeople[i];
                if (definitions.TryFindBuilding(p.Building, out DefinitionIndex b) && definitions.TryFindUnit(p.Unit, out DefinitionIndex u) && u.Value < _units)
                {
                    _giveUnit[b.Value] = u.Value;
                    _giveCount[b.Value] = p.Count;
                }
            }
        }

        private int ShamanUnit(AiContentIndex content)
        {
            if (_shamanUnit == -2)
            {
                _shamanUnit = -1;
                for (int k = 0; k < _units && _shamanUnit < 0; k++)
                {
                    if (content.IsShaman(k))
                    {
                        _shamanUnit = k;
                    }
                }
            }

            return _shamanUnit;
        }
    }
}
