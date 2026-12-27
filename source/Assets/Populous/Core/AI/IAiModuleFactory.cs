namespace Populous.AI
{
    /// <summary>Creates one module instance for a tribe's AI (registered in <see cref="AiSetup"/>; order = think order).</summary>
    public interface IAiModuleFactory
    {
        /// <summary>A new module for <paramref name="ai"/>.</summary>
        IAiModule Create(TribeAi ai);
    }
}
