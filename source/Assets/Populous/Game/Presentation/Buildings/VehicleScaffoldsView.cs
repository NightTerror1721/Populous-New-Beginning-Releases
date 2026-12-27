using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// The vehicle a hut is making (the original construction thing, general model 7): the vehicle's own model in the hut
    /// owner's colours at the hut's exit point, turned as the hut, drawn with the stage-masked face draw of buildings under
    /// construction (draw class 10) at stage clamp((wood × 4 − 1) / (cost − 1), 0, 3)
    /// (<see cref="VehicleWork.ScaffoldStage"/>). It stands only on a building's cell (the original deletes it elsewhere), at
    /// that ground + the building type's worker lift. No allocation per frame.
    /// </summary>
    public sealed class VehicleScaffoldsView : IDisposable
    {
        private const float DegreesPerStep = 360f / 2048f;
        private static readonly int StageId = Shader.PropertyToID("_Stage");

        private readonly ModelViewContext _context;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        /// <summary>A view drawing with the model materials of <paramref name="context"/>.</summary>
        public VehicleScaffoldsView(ModelViewContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>Vehicles under construction drawn by the last refresh (tests and the debug panel).</summary>
        public int Drawn { get; private set; }

        /// <summary>Draws the vehicles under construction for this frame.</summary>
        public void Refresh(IWorldView world, in CameraFrame frame)
        {
            Drawn = 0;
            if (world == null)
            {
                return;
            }

            EntityPoolView<BuildingData> buildings = world.Entities.Buildings;
            MapMetrics metrics = world.Map.Metrics;
            var ground = new TerrainSampler(world.Map);
            float unitsPerHeight = _context.Scale.UnitsPerHeight;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData hut = ref buildings.Read(slot);
                if (hut.VehicleWood <= 0 || hut.VehicleWorkers == 0 || hut.Phase != BuildingPhase.Active)
                {
                    continue;
                }

                BuildingDefinition definition = world.Definitions.Building(hut.Definition).Definition;
                if (definition.Makes == null || !world.Definitions.TryFindVehicle(definition.Makes, out DefinitionIndex vehicle))
                {
                    continue;
                }

                WorldCoord at = VehicleWork.ExitPoint(world.Definitions, metrics, in hut);
                if (!world.Footprints.TryGetBuilding(metrics.CellOf(at), out int under) || !buildings.IsAliveSlot(under))
                {
                    continue; // not on a building's cell → deleted
                }

                Vector2 cells = frame.NearestCopy(PersonViewContext.CellsOf(at.RawX, at.RawZ));
                if (!frame.IsInView(cells))
                {
                    continue;
                }

                ModelLook look = _context.LookOf(EntityKind.Vehicle, vehicle, 0);
                ModelShape shape = look.Get(_context.ChoiceOf(EntityKind.Vehicle, vehicle, 0, at), _context.LayerOf(hut.Owner));
                if (shape == null || shape.IsSprite || shape.Mesh == null)
                {
                    continue;
                }

                int lift = world.Definitions.Building(buildings.Read(under).Definition).Definition.WorkerLift;
                var origin = new Vector3(cells.x, (ground.HeightAt(at) + lift) * unitsPerHeight, cells.y);
                Matrix4x4 matrix = Matrix4x4.TRS(origin, Quaternion.Euler(0f, hut.Transform.Heading.Steps * DegreesPerStep, 0f), Vector3.one);
                Material[] materials = _context.MaterialsFor(shape.Mesh, hut.Owner);
                int cost = world.Definitions.Vehicle(vehicle).Definition.WoodCost;
                _block.Clear();
                _block.SetFloat(StageId, VehicleWork.ScaffoldStage(hut.VehicleWood, cost));
                _block.SetFloat(ModelViewContext.FogMoverId, 1f);
                for (int sub = 0; sub < shape.Mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    Graphics.DrawMesh(shape.Mesh, matrix, materials[sub], 0, null, sub, _block);
                }

                Drawn++;
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
