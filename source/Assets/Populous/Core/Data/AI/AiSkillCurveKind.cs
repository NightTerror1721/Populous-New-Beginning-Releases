namespace Populous.Data.AI
{
    /// <summary>How a skill curve acts on its parameter (AI design, catalogue <c>skill</c>).</summary>
    public enum AiSkillCurveKind : byte
    {
        /// <summary>The curve's value replaces the layers below (in the parameter's own unit).</summary>
        Value = 0,

        /// <summary>The curve's value is a percent that multiplies the value of the layers below (character or default).</summary>
        Scale = 1,
    }
}
