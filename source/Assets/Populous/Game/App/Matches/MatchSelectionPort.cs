using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Selection;
using Populous.UI.Hud.Ports;

namespace Populous.App.Matches
{
    /// <summary>
    /// The panel's selection port for a match (plan F13.4): selecting by type is a <c>selection.query</c>; deselecting keeps
    /// the rest of the selection (<c>selection.units</c>, Replace); zooming walks the tribe's people of that type in slot order
    /// and hands each position to <see cref="Focus"/> (the camera). No allocation per call.
    /// </summary>
    public sealed class MatchSelectionPort : ISelectionPort
    {
        private readonly EntityId[] _keep = new EntityId[OrderLimits.MaxListedUnits];
        private int _zoomSlot = -1;

        /// <summary>The match read.</summary>
        public IWorldView World { get; set; }

        /// <summary>Where commands go.</summary>
        public ICommandSink Commands { get; set; }

        /// <summary>The local player's origin.</summary>
        public CommandOrigin Origin { get; set; }

        /// <summary>Moves the camera to a point (the viewer's planet camera).</summary>
        public Action<WorldCoord> Focus { get; set; }

        /// <inheritdoc/>
        public void SelectOfType(TribeId tribe, DefinitionIndex unit, int count, bool onScreenOnly) =>
            Commands?.Submit(new SelectByQueryCommand(unit.Value, SelectByQueryCommand.AnyBucket, Math.Max(0, count), SelectionMode.Add), Origin);

        /// <inheritdoc/>
        public void DeselectOfType(TribeId tribe, DefinitionIndex unit, int count)
        {
            IWorldView world = World;
            if (world == null || Commands == null)
            {
                return;
            }

            int drop = count <= 0 ? int.MaxValue : count;
            int kept = 0;
            foreach (EntityId id in world.Selection.Selected(tribe))
            {
                if (drop > 0 && world.Entities.Units.TryRead(id, out int slot) && world.Entities.Units.Read(slot).Definition == unit)
                {
                    drop--;
                    continue;
                }

                if (kept < _keep.Length)
                {
                    _keep[kept++] = id;
                }
            }

            Commands.Submit(new SelectUnitsCommand(SelectionMode.Replace, _keep, kept), Origin);
        }

        /// <inheritdoc/>
        public void ZoomToNextOfType(TribeId tribe, DefinitionIndex unit)
        {
            IWorldView world = World;
            if (world == null || Focus == null)
            {
                return;
            }

            EntityPoolView<UnitData> units = world.Entities.Units;
            int high = units.HighWater;
            for (int step = 1; step <= high; step++)
            {
                int slot = (_zoomSlot + step) % Math.Max(1, high);
                if (slot < 0 || !units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData data = ref units.Read(slot);
                if (data.Owner == tribe && data.Definition == unit)
                {
                    _zoomSlot = slot;
                    Focus(data.Transform.Position);
                    return;
                }
            }
        }

        /// <inheritdoc/>
        public void SelectShaman(TribeId tribe) => Commands?.Submit(new SelectShamanCommand(), Origin);

        /// <inheritdoc/>
        public void ZoomToShaman(TribeId tribe)
        {
            IWorldView world = World;
            if (world == null || Focus == null || !world.Entities.Units.TryRead(world.ShamanLife.ShamanOf(tribe), out int slot))
            {
                return;
            }

            Focus(world.Entities.Units.Read(slot).Transform.Position);
        }
    }
}
