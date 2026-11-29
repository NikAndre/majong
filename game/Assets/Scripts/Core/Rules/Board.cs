using System;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Rules
{
    /// <summary>
    /// Неизменяемое поле уровня: позиции, виды, модификаторы и граф перекрытий (§3.2).
    /// Строится один раз при загрузке и разделяется между всеми <see cref="GameState"/> этого уровня
    /// (игра, солвер, перебор).
    /// </summary>
    public sealed class Board
    {
        public const int MaxKinds = LevelParser.MaxKinds;

        private readonly int[] _x;
        private readonly int[] _y;
        private readonly int[] _z;
        private readonly int[] _kind;
        private readonly bool[] _ice;
        private readonly bool[] _hidden;
        private readonly int[] _lockKeyKind;

        // CSR: для плитки t кто её перекрывает — _coverers[_coverersStart[t] .. _coverersStart[t+1])
        private readonly int[] _coverersStart;
        private readonly int[] _coverers;
        // CSR: кого плитка t перекрывает
        private readonly int[] _coveredStart;
        private readonly int[] _covered;

        private readonly int[] _tilesPerKind;
        private readonly int[] _topDown;
        private readonly bool[] _isLockKey;

        public LevelDefinition Level { get; }
        public int TileCount { get; }
        public int KindCount { get; }
        /// <summary>Ширина поля в полуплитках: max(x) + 2 (§3.1).</summary>
        public int Width { get; }
        /// <summary>Высота поля в полуплитках: max(y) + 2 (§3.1).</summary>
        public int Height { get; }
        public int LayerCount { get; }
        public bool HasLocks { get; }

        public Board(LevelDefinition level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            int n = level.Tiles.Count;
            TileCount = n;
            KindCount = level.Kinds.Count;

            _x = new int[n];
            _y = new int[n];
            _z = new int[n];
            _kind = new int[n];
            _ice = new bool[n];
            _hidden = new bool[n];
            _lockKeyKind = new int[n];
            _tilesPerKind = new int[MaxKinds];
            _isLockKey = new bool[MaxKinds];

            int maxX = 0, maxY = 0, maxZ = 0;
            for (int i = 0; i < n; i++)
            {
                TileDefinition t = level.Tiles[i];
                _x[i] = t.X;
                _y[i] = t.Y;
                _z[i] = t.Z;
                _kind[i] = t.Kind;
                _ice[i] = t.Mods.Ice;
                _hidden[i] = t.Mods.Hidden;
                _lockKeyKind[i] = t.Mods.LockKeyKind;
                if (t.Mods.HasLock)
                {
                    HasLocks = true;
                    if (t.Mods.LockKeyKind < MaxKinds) _isLockKey[t.Mods.LockKeyKind] = true;
                }
                if (t.Kind >= 0 && t.Kind < MaxKinds) _tilesPerKind[t.Kind]++;
                if (t.X > maxX) maxX = t.X;
                if (t.Y > maxY) maxY = t.Y;
                if (t.Z > maxZ) maxZ = t.Z;
            }
            Width = n > 0 ? maxX + 2 : 0;
            Height = n > 0 ? maxY + 2 : 0;
            LayerCount = n > 0 ? maxZ + 1 : 0;

            // Порядок «сверху вниз» (по убыванию z, при равенстве — по индексу): перекрывающие идут раньше перекрытых.
            _topDown = new int[n];
            for (int i = 0; i < n; i++) _topDown[i] = i;
            int[] zs = _z;
            Array.Sort(_topDown, (a, b) => zs[a] != zs[b] ? zs[b].CompareTo(zs[a]) : a.CompareTo(b));

            // Граф перекрытий: O(n²) один раз, n ≤ 300.
            var coverCount = new int[n];
            var coveredCount = new int[n];
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    if (Covers(a, b))
                    {
                        coverCount[b]++;
                        coveredCount[a]++;
                    }
                }
            }
            _coverersStart = new int[n + 1];
            _coveredStart = new int[n + 1];
            for (int i = 0; i < n; i++)
            {
                _coverersStart[i + 1] = _coverersStart[i] + coverCount[i];
                _coveredStart[i + 1] = _coveredStart[i] + coveredCount[i];
            }
            _coverers = new int[_coverersStart[n]];
            _covered = new int[_coveredStart[n]];
            var fillCoverers = new int[n];
            var fillCovered = new int[n];
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    if (!Covers(a, b)) continue;
                    _coverers[_coverersStart[b] + fillCoverers[b]++] = a;
                    _covered[_coveredStart[a] + fillCovered[a]++] = b;
                }
            }
        }

        /// <summary>
        /// Правило §3.2: A перекрывает B ⇔ A.z &gt; B.z и |ΔX| &lt; 2 и |ΔY| &lt; 2.
        /// Единственное определение перекрытия в проекте.
        /// </summary>
        public static bool Covers(int ax, int ay, int az, int bx, int by, int bz)
        {
            if (az <= bz) return false;
            int dx = ax - bx;
            int dy = ay - by;
            return dx > -2 && dx < 2 && dy > -2 && dy < 2;
        }

        /// <summary>Плитка a перекрывает плитку b (по позициям, без учёта того, на поле ли они).</summary>
        public bool Covers(int a, int b) => Covers(_x[a], _y[a], _z[a], _x[b], _y[b], _z[b]);

        public int GetX(int tile) => _x[tile];
        public int GetY(int tile) => _y[tile];
        public int GetZ(int tile) => _z[tile];
        public int GetKind(int tile) => _kind[tile];
        public bool HasIce(int tile) => _ice[tile];
        public bool IsHidden(int tile) => _hidden[tile];
        /// <summary>Вид-ключ замка или -1.</summary>
        public int GetLockKeyKind(int tile) => _lockKeyKind[tile];

        /// <summary>Сколько плиток этого вида на уровне.</summary>
        public int GetTileCountOfKind(int kind) => _tilesPerKind[kind];

        /// <summary>Плитки, перекрывающие данную (статично, без учёта того, что уже снято).</summary>
        public ReadOnlySpan<int> GetCoverers(int tile) =>
            new ReadOnlySpan<int>(_coverers, _coverersStart[tile], _coverersStart[tile + 1] - _coverersStart[tile]);

        /// <summary>Плитки, которые данная перекрывает (статично).</summary>
        public ReadOnlySpan<int> GetCovered(int tile) =>
            new ReadOnlySpan<int>(_covered, _coveredStart[tile], _coveredStart[tile + 1] - _coveredStart[tile]);

        /// <summary>Плитки по убыванию слоя: каждая перекрывающая стоит раньше перекрытой.</summary>
        public ReadOnlySpan<int> TopDownOrder => _topDown;

        /// <summary>Есть ли на уровне замки с этим видом-ключом.</summary>
        public bool IsLockKey(int kind) => _isLockKey[kind];

        /// <summary>Число перекрывающих плиток в начале уровня.</summary>
        public int GetInitialCoverCount(int tile) => _coverersStart[tile + 1] - _coverersStart[tile];
    }
}
