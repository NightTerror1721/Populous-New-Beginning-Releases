using System;
using Populous.Data.Worlds;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// One imported model: its id and either the mesh it is drawn with or the sprite of the world atlas it is drawn as
    /// (<see cref="ModelSprite"/>). Ids are namespaced like world ids ("original/b2-107" = record 107 of the original's
    /// object bank 2, "original/fx-346" = sprite 346 of its effects bank; a mod uses its own namespace).
    /// </summary>
    public sealed class ModelDefinition
    {
        /// <summary>A mesh model.</summary>
        /// <exception cref="ArgumentException">Invalid id or empty mesh path.</exception>
        public ModelDefinition(string id, string mesh)
            : this(id, mesh, null)
        {
        }

        /// <summary>A model drawn with a mesh or as a sprite: exactly one of the two.</summary>
        /// <exception cref="ArgumentException">Invalid id, or neither or both of a mesh and a sprite.</exception>
        public ModelDefinition(string id, string mesh, ModelSprite sprite)
            : this(id, mesh, sprite, null)
        {
        }

        /// <summary>A model with where it stands on its building (<paramref name="placement"/>, null for none).</summary>
        /// <exception cref="ArgumentException">Invalid id, or neither or both of a mesh and a sprite.</exception>
        public ModelDefinition(string id, string mesh, ModelSprite sprite, ModelPlacement placement)
            : this(id, mesh, sprite, placement, null)
        {
        }

        /// <summary>A model that may animate through keyframes (<paramref name="frames"/>: its morph slot; meshes only).</summary>
        /// <exception cref="ArgumentException">Invalid id, both or neither of mesh and sprite, or frames on a sprite.</exception>
        public ModelDefinition(string id, string mesh, ModelSprite sprite, ModelPlacement placement, ModelFrames frames)
        {
            if (frames != null && sprite != null)
            {
                throw new ArgumentException("model " + id + ": a sprite has no keyframes");
            }

            Frames = frames;
            Placement = placement;
            Id = RequireId(id, "model");
            bool hasMesh = !string.IsNullOrEmpty(mesh);
            if (hasMesh == (sprite != null))
            {
                string problem = hasMesh ? " has both a mesh and a sprite" : " has neither a mesh nor a sprite";
                throw new ArgumentException("model " + id + problem);
            }

            Mesh = hasMesh ? mesh : null;
            Sprite = sprite;
        }

        /// <summary>"original/b2-107".</summary>
        public string Id { get; }

        /// <summary>Path of the mesh, relative to the content root ("Art/Models/Bank2.asset#107"); null for a sprite.</summary>
        public string Mesh { get; }

        /// <summary>The sprite of the world atlas; null for a mesh.</summary>
        public ModelSprite Sprite { get; }

        /// <summary>Where the model stands relative to its building's anchor cell; null: on it.</summary>
        public ModelPlacement Placement { get; }

        /// <summary>
        /// Its keyframes when it animates (the original's morph slot of the object, <c>objects/morph0-k.dat</c>), or null: drawn
        /// as one of them or between two.
        /// </summary>
        public ModelFrames Frames { get; }

        /// <summary>True when the model is drawn as a sprite.</summary>
        public bool IsSprite => Sprite != null;

        /// <summary>Returns a valid namespaced id or throws (same rules as <see cref="WorldIds"/>).</summary>
        /// <exception cref="ArgumentException">Not "&lt;namespace&gt;/&lt;name&gt;".</exception>
        public static string RequireId(string id, string what)
        {
            if (!WorldIds.IsValid(id))
            {
                throw new ArgumentException("invalid " + what + " id \"" + id + "\" (\"<namespace>/<name>\", lower-case letters, digits and '-')");
            }

            return id;
        }
    }
}
