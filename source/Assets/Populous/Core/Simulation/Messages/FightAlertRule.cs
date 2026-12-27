using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Messages
{
    /// <summary>
    /// When a fight, preach or shot becomes an alert icon: the local tribe is one side, the place is off the screen (more than
    /// 0xfff units from the camera's point), and no alert of the same group lies within 0x91 half-cells² of it nor does the
    /// cooldown hold the place. The icon is filled with the other tribe's colour.
    /// </summary>
    public static class FightAlertRule
    {
        /// <summary>Half-cell distance² (whole cells) that counts as the same place (0x91).</summary>
        public const int SamePlace = 0x91;

        /// <summary>World units² from the camera point beyond which the place is off the screen (0xffffff).</summary>
        public const long OffScreen = 0xffffff;

        /// <summary>
        /// Posts the alert of fight group <paramref name="group"/> (1 battle, 2 preach, 3 shots) at <paramref name="at"/>
        /// between
        /// <paramref name="a"/> and <paramref name="b"/>; its serial, or 0 when the rule says no.
        /// </summary>
        /// <param name="camera">The point the camera looks at (also the alert's way back).</param>
        /// <param name="cameraAngle">The camera heading now, 0 … 2047.</param>
        public static int TryPost(MessageQueue queue, in MapMetrics metrics, TribeId local, TribeId a, TribeId b, int group, WorldCoord at,
            WorldCoord camera, int cameraAngle = 0)
        {
            if (queue == null || group <= 0 || (a != local && b != local))
            {
                return 0;
            }

            int kind = queue.Kinds.OfFightGroup(group);
            if (kind < 0 || MessageQueue.UnitsSquared(metrics, camera, at) <= OffScreen || queue.NearFightAlert(kind, at, metrics, SamePlace))
            {
                return 0;
            }

            MessagePost post = MessagePost.Empty;
            post.Location = at;
            post.Tribe = a == local ? b : a;
            post.Camera = camera;
            post.CameraAngle = cameraAngle;
            return queue.Post(kind, post);
        }
    }
}
