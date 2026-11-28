using System.Collections.Generic;
using TileMatch.Core.Rules;

namespace TileMatch.LevelTools.Solver
{
    /// <summary>
    /// Множество посещённых состояний перебора по ключу Core (<see cref="GameState.WriteStateKey"/>).
    /// Ключ до 256 бит (до 128 плиток) хранится точно. Длиннее — сворачивается в 256 бит хешем:
    /// вероятность ложного совпадения ~ n² / 2^257, для доказательства cannotLose это помечается
    /// в результате (<see cref="IsExact"/> = false).
    /// </summary>
    internal sealed class StateKeySet
    {
        private readonly HashSet<Key256> _set = new HashSet<Key256>();
        private readonly ulong[] _buffer;
        private readonly int _length;

        public StateKeySet(GameState state)
        {
            _length = state.StateKeyLength;
            _buffer = new ulong[_length];
            IsExact = _length <= 4;
        }

        public bool IsExact { get; }
        public int Count => _set.Count;

        /// <summary>Добавить текущее состояние партии. false — уже было.</summary>
        public bool Add(GameState state)
        {
            state.WriteStateKey(_buffer);
            return _set.Add(Make());
        }

        public bool Contains(GameState state)
        {
            state.WriteStateKey(_buffer);
            return _set.Contains(Make());
        }

        public void Clear() => _set.Clear();

        private Key256 Make()
        {
            if (_length <= 4)
            {
                return new Key256(
                    _buffer[0],
                    _length > 1 ? _buffer[1] : 0,
                    _length > 2 ? _buffer[2] : 0,
                    _length > 3 ? _buffer[3] : 0);
            }
            ulong a = 0x9E3779B97F4A7C15UL, b = 0xC2B2AE3D27D4EB4FUL, c = 0x165667B19E3779F9UL, d = 0x27D4EB2F165667C5UL;
            for (int i = 0; i < _length; i++)
            {
                ulong w = _buffer[i];
                a = Mix(a ^ w);
                b = Mix(b + w * 0xFF51AFD7ED558CCDUL);
                c = Mix(c ^ (w + (ulong)i));
                d = Mix(d + (w ^ 0xC4CEB9FE1A85EC53UL) + (ulong)i * 31UL);
            }
            return new Key256(a, b, c, d);
        }

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private readonly struct Key256 : System.IEquatable<Key256>
        {
            private readonly ulong _a, _b, _c, _d;

            public Key256(ulong a, ulong b, ulong c, ulong d)
            {
                _a = a; _b = b; _c = c; _d = d;
            }

            public bool Equals(Key256 o) => _a == o._a && _b == o._b && _c == o._c && _d == o._d;
            public override bool Equals(object obj) => obj is Key256 o && Equals(o);

            public override int GetHashCode()
            {
                ulong h = _a * 31 + _b;
                h = h * 31 + _c;
                h = h * 31 + _d;
                return (int)(h ^ (h >> 32));
            }
        }
    }
}
