using Populous.AI.Operations;

namespace Populous.AI.Ports
{
    /// <summary>
    /// Adds and removes defence posts for other managers and scripts (Defence offers it; posts plan): the post gets its units
    /// from Defence, which staffs and keeps every post of the plan.
    /// </summary>
    public interface IPostRegistry
    {
        /// <summary>Adds <paramref name="post"/> (its <see cref="DefencePost.Id"/> is given); returns the id, 0 when the plan is full.</summary>
        int AddPost(in AiContext context, in DefencePost post);

        /// <summary>Removes the post <paramref name="id"/>: its units are free again. False when there is none.</summary>
        bool RemovePost(in AiContext context, int id);
    }
}
