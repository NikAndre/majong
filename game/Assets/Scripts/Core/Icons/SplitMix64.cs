namespace TileMatch.Core.Icons
{
    /// <summary>
    /// ГПСЧ SplitMix64 (Стил, Ли, Флад, 2014) — свой, чтобы результат не зависел от платформы и версии (§4.2).
    /// System.Random и UnityEngine.Random для детерминированных данных не используются.
    /// </summary>
    public struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed) => _state = seed;

        public ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
