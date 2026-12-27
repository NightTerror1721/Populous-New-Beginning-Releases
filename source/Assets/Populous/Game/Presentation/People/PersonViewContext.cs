using System;
using Populous.Core.Spatial;
using Populous.Presentation.Terrain;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// What every person view of a match shares: the look of each unit definition (by its index in the match), the
    /// size of a sprite cell in the world, the vertical scale and the <see cref="PersonBatch"/> every view draws into.
    /// Built once when a match is shown; the views only read it.
    /// </summary>
    public sealed class PersonViewContext : IDisposable
    {
        /// <summary>Clip shown standing, and when a look has no clip for the pose.</summary>
        public const string StandClip = "stand";

        /// <summary>Clip shown walking.</summary>
        public const string WalkClip = "walk";

        private PersonLook[] _lookByDefinition = Array.Empty<PersonLook>();
        private string[] _deathClips = Array.Empty<string>();
        private Populous.Data.Definitions.DeathDefinition[] _deaths = Array.Empty<Populous.Data.Definitions.DeathDefinition>();

        /// <summary>A context drawing with <paramref name="batchShader"/> (<c>Populous/EntitySpriteBatch</c>).</summary>
        public PersonViewContext(UnitAppearanceCatalog catalog, Shader batchShader, TerrainScale scale)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Batch = new PersonBatch(batchShader);
            Scale = scale;
            UnitsPerPixel = catalog.CellWorldHeight / 96f;
        }

        /// <summary>The looks.</summary>
        public UnitAppearanceCatalog Catalog { get; }

        /// <summary>Vertical scale of the terrain (people stand at their altitude on it).</summary>
        public TerrainScale Scale { get; }

        /// <summary>World size of one sprite pixel: a 96-pixel cell is <see cref="UnitAppearanceCatalog.CellWorldHeight"/> tall.</summary>
        public float UnitsPerPixel { get; }

        /// <summary>How people keep their size on screen (set by the owner of the views).</summary>
        public PersonSizing Sizing { get; set; } = PersonSizing.Original;

        /// <summary>Distance from the eye to the view's focus along the view direction this frame (Unity units).</summary>
        public float FocusDepth { get; set; }

        /// <summary>The batch every view adds itself to when refreshed.</summary>
        public PersonBatch Batch { get; }

        /// <summary>False while people are not drawn (hidden from the panel): nobody is picked then.</summary>
        public bool Drawing { get; set; } = true;

        /// <summary>
        /// The tribe whose eyes draw the people (the local player): its invisible people and ghosts look faint, other tribes'
        /// invisible people are not drawn. Neutral sees every one faint.
        /// </summary>
        public Populous.Core.Identity.TribeId Viewer { get; set; }

        /// <summary>Looks up the look of every unit definition of a match (call when a match is shown).</summary>
        public void BindDefinitions(MatchDefinitions definitions)
        {
            _lookByDefinition = new PersonLook[definitions?.UnitCount ?? 0];
            for (int i = 0; i < _lookByDefinition.Length; i++)
            {
                Catalog.TryGetLook(definitions.Unit(DefinitionIndex.FromInt(i)).Id, out PersonLook look);
                _lookByDefinition[i] = look;
            }

            DisguiseLook = Catalog.Placeholder;
            for (int i = 0; i < _lookByDefinition.Length; i++)
            {
                if (definitions.Unit(DefinitionIndex.FromInt(i)).Role == Populous.Data.Definitions.UnitRole.Brave)
                {
                    DisguiseLook = _lookByDefinition[i] ?? Catalog.Placeholder;
                    break;
                }
            }

            int deaths = definitions?.Source.Deaths.Count ?? 0;
            _deathClips = new string[deaths];
            _deaths = new Populous.Data.Definitions.DeathDefinition[deaths];
            for (int i = 0; i < deaths; i++)
            {
                _deaths[i] = definitions.Source.Deaths[i];
                _deathClips[i] = _deaths[i].Pose;
            }

            Tables.Build(this, definitions);
        }

        /// <summary>The clip a death names (<see cref="Populous.Data.Definitions.DeathDefinition.Pose"/>), or null.</summary>
        public string DeathClipOf(int deathPlusOne) =>
            deathPlusOne > 0 && deathPlusOne <= _deathClips.Length ? _deathClips[deathPlusOne - 1] : null;

        /// <summary>The death a unit dies (its <c>DeathPlusOne</c>), or null.</summary>
        public Populous.Data.Definitions.DeathDefinition DeathOf(int deathPlusOne) =>
            deathPlusOne > 0 && deathPlusOne <= _deaths.Length ? _deaths[deathPlusOne - 1] : null;

        /// <summary>
        /// The look another tribe sees on a disguised spy (the brave's [I]): the first brave type's.
        /// </summary>
        public PersonLook DisguiseLook { get; private set; }

        /// <summary>The look of a unit definition; the placeholder when unknown.</summary>
        public PersonLook LookOf(DefinitionIndex definition) =>
            definition.Value < _lookByDefinition.Length ? _lookByDefinition[definition.Value] : Catalog.Placeholder;

        /// <summary>Releases the batch.</summary>
        public void Dispose()
        {
            Batch.Dispose();
            Tables.Dispose();
            Sets.Dispose();
            Output.Dispose();
        }

        /// <summary>This frame's result per unit slot (what the views pick with).</summary>
        public PersonFrameOutput Output { get; } = new PersonFrameOutput();

        /// <summary>The looks as native tables for <see cref="PersonFrame"/> (built by <see cref="BindDefinitions"/>, plan F18.1 P6).</summary>
        public PersonTables Tables { get; } = new PersonTables();

        /// <summary>This frame's hunters, carried people and shown garrisons (filled before the people are drawn).</summary>
        public PersonFrameSets Sets { get; } = new PersonFrameSets();

        /// <summary>Unity position of a unit's foot (map copy nearest the focus) from its sub-unit coordinates.</summary>
        public static Vector2 CellsOf(int rawX, int rawZ)
        {
            const float subUnitsPerCell = MapMetrics.UnitsPerCell * WorldCoord.SubUnitsPerUnit;
            return new Vector2(rawX / subUnitsPerCell, rawZ / subUnitsPerCell);
        }

        /// <summary>
        /// The unit quad of a <c>Populous/EntitySprite</c> billboard (corners 0 … 1, placed by the shader). The caller
        /// destroys it.
        /// </summary>
        public static Mesh BuildQuad(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            // The shader moves the corners around the foot and bends them with the planet: keep it from being culled.
            mesh.bounds = new Bounds(new Vector3(0, 1, 0), new Vector3(8, 8, 8));
            return mesh;
        }
    }
}
