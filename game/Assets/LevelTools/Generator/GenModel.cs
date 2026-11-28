using System;
using System.Collections.Generic;
using TileMatch.Core.Icons;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>Детерминированный ГПСЧ генератора поверх SplitMix64 из Core (тот же, что для иконок §4.2).</summary>
    public sealed class GenRandom
    {
        private SplitMix64 _rng;

        public GenRandom(ulong seed)
        {
            _rng = new SplitMix64(seed);
        }

        public int Next(int maxExclusive) => maxExclusive <= 1 ? 0 : (int)(_rng.Next() % (ulong)maxExclusive);
        public int Range(int minInclusive, int maxInclusive) => minInclusive + Next(maxInclusive - minInclusive + 1);
        public double NextDouble() => (_rng.Next() >> 11) * (1.0 / (1UL << 53));
        public bool Chance(double p) => NextDouble() < p;

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }

    /// <summary>Плитка в генераторе: позиция в полуплитках и вид (-1 — ещё не назначен).</summary>
    public sealed class GenTile
    {
        public int X, Y, Z;
        public int Kind = -1;

        public GenTile(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Пересечение площадей в плоскости (без учёта слоя). Правило перекрытия — в Core (Board.Covers).</summary>
        public bool OverlapsInPlane(GenTile o) => Math.Abs(X - o.X) < 2 && Math.Abs(Y - o.Y) < 2;
    }

    /// <summary>Уровень в генераторе до записи в JSON.</summary>
    public sealed class GenLevel
    {
        public string Id;
        public int Number;
        public string Difficulty = "easy";
        public bool CannotLose;
        public string TutorialTopic;
        /// <summary>Шаги обучения — ссылки на плитки (индексы пересчитываются после сортировки, §3.3).</summary>
        public readonly List<GenTile> TutorialSteps = new List<GenTile>();
        public bool ComboEnabled = true;
        public int KindCount;
        public uint KindSeed;
        public readonly List<GenTile> Tiles = new List<GenTile>();

        /// <summary>Данные редактора (поле editor, движок игнорирует).</summary>
        public string GeneratorName;
        public ulong GeneratorSeed;
        public string GeneratorParams;
        public string Silhouette;
        public string Notes;

        /// <summary>Нормализация (§3.1) и канонический порядок (§3.3).</summary>
        public void Normalize()
        {
            if (Tiles.Count == 0) return;
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            foreach (GenTile t in Tiles)
            {
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                minZ = Math.Min(minZ, t.Z);
            }
            foreach (GenTile t in Tiles)
            {
                t.X -= minX;
                t.Y -= minY;
                t.Z -= minZ;
            }
            Tiles.Sort((a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        }

        public int Width
        {
            get
            {
                int m = 0;
                foreach (GenTile t in Tiles) m = Math.Max(m, t.X);
                return m + 2;
            }
        }

        public int Height
        {
            get
            {
                int m = 0;
                foreach (GenTile t in Tiles) m = Math.Max(m, t.Y);
                return m + 2;
            }
        }

        public int Layers
        {
            get
            {
                int m = 0;
                foreach (GenTile t in Tiles) m = Math.Max(m, t.Z);
                return m + 1;
            }
        }
    }
}
