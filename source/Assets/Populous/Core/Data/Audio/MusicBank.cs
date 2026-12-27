using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>A the original drum bank (<c>popdrum&lt;k&gt;22.sdt</c>, loops 1–4).</summary>
    public sealed class MusicBank
    {
        /// <summary>Loop 1: no fight.</summary>
        public string Calm;

        /// <summary>Loop 2: our people attack a building area; once after a fight.</summary>
        public string Attack;

        /// <summary>Loop 3: our people fight.</summary>
        public string Fight;

        /// <summary>Loop 4: every <see cref="MusicSet.FightAltEvery"/>th fight loop (null: <see cref="Fight"/>).</summary>
        public string FightAlt;
    }
}
