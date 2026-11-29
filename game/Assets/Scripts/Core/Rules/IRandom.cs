using TileMatch.Core.Icons;

namespace TileMatch.Core.Rules
{
    /// <summary>
    /// Источник случайности для бустера «Перемешать» (§5, §7.6): Core получает его снаружи.
    /// Игра даёт свой (например, от времени), тесты и бот — с фиксированным сидом.
    /// </summary>
    public interface IRandom
    {
        /// <summary>Случайное целое в [0, maxExclusive), maxExclusive ≥ 1.</summary>
        int Next(int maxExclusive);
    }

    /// <summary>Детерминированный <see cref="IRandom"/> на SplitMix64. Без аллокаций.</summary>
    public sealed class SplitMixRandom : IRandom
    {
        private SplitMix64 _rng;

        public SplitMixRandom(ulong seed) => _rng = new SplitMix64(seed);

        public int Next(int maxExclusive) => maxExclusive <= 1 ? 0 : (int)(_rng.Next() % (ulong)maxExclusive);

        /// <summary>Начать последовательность заново с другим сидом (без аллокаций).</summary>
        public void Reseed(ulong seed) => _rng = new SplitMix64(seed);
    }
}
