using System;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.Core.Hashing;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Spells;

namespace Populous.AI.Operations
{
    /// <summary>The Terrain manager's sites (plan F15.9b, part TerrainSite; Lua <c>ai.terrain:addSite{}</c>, <c>site:remove()</c>).</summary>
    public sealed partial class TerrainModule
    {
        /// <summary>Sites a tribe holds at most.</summary>
        public const int MaxSites = 32;

        private readonly TerrainSite[] _sites = new TerrainSite[MaxSites];
        private int _siteCount;

        /// <summary>Sites added so far (removed and spent ones included: indices stay stable).</summary>
        public int SiteCount => _siteCount;

        /// <summary>Site <paramref name="index"/>.</summary>
        public ref readonly TerrainSite SiteAt(int index) => ref _sites[index];

        /// <summary>
        /// Adds a site and returns its index; −1 when the tribe holds <see cref="MaxSites"/> already. Only
        /// <see cref="TerrainUse.Bridge"/> sites for now (the other uses get sites with the route planner).
        /// </summary>
        /// <exception cref="ArgumentException">A use other than Bridge.</exception>
        public int AddSite(in TerrainSite site)
        {
            if (site.Use != TerrainUse.Bridge)
            {
                throw new ArgumentException("only Bridge sites are supported yet", nameof(site));
            }

            if (_siteCount >= MaxSites)
            {
                return -1;
            }

            _sites[_siteCount] = site;
            _sites[_siteCount].Spent = false;
            _sites[_siteCount].RetryTick = 0;
            return _siteCount++;
        }

        /// <summary>Removes site <paramref name="index"/> (it is never cast again; a plan already under way goes on).</summary>
        public void RemoveSite(int index)
        {
            if ((uint)index >= (uint)_siteCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            _sites[index].Spent = true;
        }

        private bool HasSites(TerrainUse use)
        {
            for (int i = 0; i < _siteCount; i++)
            {
                if (_sites[i].Use == use && !_sites[i].Spent)
                {
                    return true;
                }
            }

            return false;
        }

        // A plan for every live Bridge site whose target is out of reach on foot (sites are not capped by maxTerrainPlans).
        private void PlanSiteBridges(in AiContext context, ISpellPlanner spells)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            WorldCoord home = _ai.Base.Centre;
            int spell = SpellFor(TerrainUse.Bridge, context, spells);
            for (int i = 0; i < _siteCount && _planCount < MaxPlans; i++)
            {
                ref readonly TerrainSite site = ref _sites[i];
                if (site.Use != TerrainUse.Bridge || site.Spent || site.RetryTick > context.Tick || HasPlanFor(i)
                    || (!site.Tribe.IsNeutral && (!view.Tribes.IsStanding(site.Tribe) || view.Relations.IsAllied(site.Tribe, context.Tribe)))
                    || map.Reachable(view, home, site.Target, MoveDomain.Foot))
                {
                    continue;
                }

                CellCoord spot = site.Cast;
                if (!site.HasCast && !TryPickSpot(context, spell, site.Target, out spot))
                {
                    continue;
                }

                Add(TerrainUse.Bridge, spell, site.Target, true, spot, site.Target, map.LandmassOf(view, site.Target), i, context);
            }
        }

        // The cast spot for a target the AI did not get one for: the base land mass's coast point nearest the target whose
        // plain range (at its altitude, no tower) reaches it; false when none does (towers come later).
        private bool TryPickSpot(in AiContext context, int spell, WorldCoord target, out CellCoord spot)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            int own = HomeLand.Mass(context, _ai.Base);
            int range = view.Definitions.Source.Spells[spell].Range;
            var bands = view.Definitions.Rules.AltitudeRangeBonusPercent;
            int towerPercent = view.Definitions.Source.SpellRules.TowerRangePercent;
            int best = -1;
            int bestDistance = int.MaxValue;
            spot = default;
            for (int i = 0; i < map.CoastCount; i++)
            {
                ref readonly CoastPoint coast = ref map.CoastAt(i);
                int distance = metrics.DistanceUnits(coast.Land, target);
                if (coast.Landmass != own || distance >= bestDistance)
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(coast.Land);
                if (distance <= SpellRange.Compute(range, bands, view.Map.Heights[cell.X, cell.Z], false, towerPercent))
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            if (best < 0)
            {
                return false;
            }

            spot = metrics.CellOf(map.CoastAt(best).Land);
            return true;
        }

        private bool HasPlanFor(int site)
        {
            for (int i = 0; i < _planCount; i++)
            {
                if (_plans[i].Site == site)
                {
                    return true;
                }
            }

            return false;
        }

        private void AppendSitesTo(ref StateHasher hasher)
        {
            hasher.Add(_siteCount);
            for (int i = 0; i < _siteCount; i++)
            {
                _sites[i].AppendTo(ref hasher);
            }
        }
    }
}
