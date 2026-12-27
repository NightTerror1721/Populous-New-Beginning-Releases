using System;

namespace Populous.Audio.Voices
{
    public static class VoiceAllocator
    {
        /// <summary>The score of a voice: priority 0 … 255, attenuation 0 … 7, voices of the same sound playing.</summary>
        public static int Score(int priority, int attenuation, int playingOfSound, bool loop)
        {
            int shift = attenuation + (loop ? 2 * playingOfSound : playingOfSound);
            return shift >= 31 ? 0 : (priority << 8) >> shift;
        }

        /// <summary>
        /// The slot for a new voice of score <paramref name="candidateScore"/> among the first <paramref name="max"/> of
        /// <paramref name="voices"/>: a free (inactive) one, else the lowest-scoring active one when the candidate's score is
        /// at least its score, else −1 (refused). <paramref name="playing"/> holds the voices playing of each sound index.
        /// Fading voices count as free only once silent, so they are never stolen twice.
        /// </summary>
        public static int Choose(int candidateScore, ReadOnlySpan<VoiceState> voices, int max, ReadOnlySpan<int> playing)
        {
            int count = Math.Min(max, voices.Length);
            int lowest = -1;
            int lowestScore = int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                ref readonly VoiceState v = ref voices[i];
                if (!v.Active)
                {
                    return i;
                }

                if (v.Stopping)
                {
                    continue;
                }

                int sound = v.Sound.Value;
                int score = Score(v.Priority, v.Attenuation, (uint)sound < (uint)playing.Length ? playing[sound] : 0, v.Loop);
                if (score < lowestScore)
                {
                    lowestScore = score;
                    lowest = i;
                }
            }

            return lowest >= 0 && candidateScore >= lowestScore ? lowest : -1;
        }
    }
}
