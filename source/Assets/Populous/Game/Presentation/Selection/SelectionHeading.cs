using Populous.Core.Mathematics;
using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The heading a selection box is aligned with, from the camera as drawn (plan F6.4). A <c>GroundBox</c> runs along
    /// the heading's right axis <c>(cos h, −sin h)</c> and forward axis <c>(sin h, cos h)</c> in map x, z; the drawn map
    /// puts x and z on Unity's x and z, so the heading whose right axis is the camera's right flattened onto the ground is
    /// the one that makes the box's sides follow the screen's. Taken from the camera itself rather than from its state, so
    /// any change to the camera's yaw convention cannot turn the box.
    /// </summary>
    public static class SelectionHeading
    {
        /// <summary>The heading for a camera whose right axis is <paramref name="cameraRight"/>.</summary>
        public static Angle FromCameraRight(Vector3 cameraRight)
        {
            // Right = (cos h, −sin h) is the direction of heading h + a quarter turn (a heading moves x += sin, z += cos).
            float rightHeading = Mathf.Atan2(cameraRight.x, cameraRight.z);
            int steps = Mathf.RoundToInt(rightHeading * (Angle.StepsPerTurn / (2f * Mathf.PI))) - (Angle.StepsPerTurn / 4);
            return Angle.FromSteps(steps & Angle.StepMask);
        }
    }
}
