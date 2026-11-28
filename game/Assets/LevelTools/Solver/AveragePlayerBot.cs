using System;
using TileMatch.Core.Icons;
using TileMatch.Core.Rules;

namespace TileMatch.LevelTools.Solver
{
    /// <summary>Параметры бота. Меняются только вместе с <see cref="AveragePlayerBot.Version"/>.</summary>
    public sealed class BotProfile
    {
        /// <summary>Сколько четвертей плитки (из 4) должно быть видно, чтобы игрок узнал иконку (§13).</summary>
        public int QuartersToRecognize = 2;
        /// <summary>Вероятность заметить доступную плитку при обычном ходе.</summary>
        public double NoticeChance = 0.8;
        /// <summary>Вероятность заметить плитку, которая дополняет тройку в лотке.</summary>
        public double NoticeCompletingChance = 0.97;
        /// <summary>Вероятность сыграть «не думая» — случайную замеченную плитку.</summary>
        public double CarelessChance = 0.08;

        public static BotProfile Default => new BotProfile();
    }

    /// <summary>Итог серии партий бота на одном уровне.</summary>
    public sealed class BotRunResult
    {
        public int Games { get; internal set; }
        public int Wins { get; internal set; }
        public int OverflowLosses { get; internal set; }
        public int DeadlockLosses { get; internal set; }
        public double WinRate => Games == 0 ? 0 : (double)Wins / Games;
    }

    /// <summary>
    /// Бот «средний игрок» (стратегия — docs/specs/level-bot.md). Играет по видимому состоянию (§13):
    /// виды доступных плиток и плиток, у которых видно не меньше <see cref="BotProfile.QuartersToRecognize"/> четвертей.
    /// Виды целиком накрытых плиток и «?» рубашкой вверх не использует. Без бустеров и второго шанса.
    /// Правил не содержит: ход — <see cref="GameState.Tap"/>, всё видимое — запросы Core.
    /// Детерминирован: партия i уровня зависит только от (id уровня, i, профиль).
    /// </summary>
    public sealed class AveragePlayerBot
    {
        /// <summary>Версия бота для levels.csv. Поднимать при любой правке стратегии или профиля по умолчанию.</summary>
        public const string Version = "avg-1";
        public const int DefaultGames = 1000;

        private const int ScoreComplete = 1000;
        private const int ScoreFatal = -100000;

        private readonly Board _board;
        private readonly GameState _state;
        private readonly BotProfile _profile;
        private readonly int[] _accessible;
        private readonly int[] _candidates;
        private readonly int[] _scores;
        private readonly int[] _accessibleOfKind = new int[Board.MaxKinds];

        public AveragePlayerBot(Board board, BotProfile profile = null)
        {
            _board = board;
            _state = new GameState(board);
            _profile = profile ?? BotProfile.Default;
            _accessible = new int[board.TileCount];
            _candidates = new int[board.TileCount];
            _scores = new int[board.TileCount];
        }

        /// <summary>Сид партии: из id уровня и номера партии (FNV-1a + SplitMix64).</summary>
        public static ulong GameSeed(string levelId, int gameIndex)
        {
            ulong h = 1469598103934665603UL;
            if (levelId != null)
            {
                for (int i = 0; i < levelId.Length; i++)
                {
                    h ^= levelId[i];
                    h *= 1099511628211UL;
                }
            }
            var mix = new SplitMix64(h ^ ((ulong)gameIndex * 0x9E3779B97F4A7C15UL));
            return mix.Next();
        }

        public BotRunResult Run(string levelId, int games = DefaultGames)
        {
            var result = new BotRunResult();
            for (int g = 0; g < games; g++)
            {
                var rng = new SplitMix64(GameSeed(levelId, g));
                PlayOne(ref rng);
                result.Games++;
                if (_state.Status == GameStatus.Won) result.Wins++;
                else if (_state.LossReason == LossReason.Deadlock) result.DeadlockLosses++;
                else result.OverflowLosses++;
            }
            return result;
        }

        /// <summary>Одна партия до Won/Overflow/Lost. Overflow — проигрыш (второго шанса у бота нет).</summary>
        public GameStatus PlayOne(ref SplitMix64 rng)
        {
            _state.Reset();
            while (_state.Status == GameStatus.Playing)
            {
                int tile = ChooseMove(ref rng);
                if (tile < 0) break;
                _state.Tap(tile);
            }
            return _state.Status;
        }

        /// <summary>Видимый игроку вид плитки на поле или -1 (§13).</summary>
        private int VisibleKind(int tile)
        {
            if (!_state.IsOnBoard(tile) || !_state.IsKindKnown(tile)) return -1;
            return _state.GetUncoveredQuarters(tile) >= _profile.QuartersToRecognize ? _board.GetKind(tile) : -1;
        }

        private int ChooseMove(ref SplitMix64 rng)
        {
            int count = _state.CopyAccessibleTiles(_accessible);
            if (count == 0) return -1;
            Array.Clear(_accessibleOfKind, 0, _accessibleOfKind.Length);
            for (int i = 0; i < count; i++)
            {
                int k = VisibleKind(_accessible[i]);
                if (k >= 0) _accessibleOfKind[k]++;
            }

            int trayCount = _state.TrayCount;
            int capacity = _state.TrayCapacity;

            // Внимание: какие плитки игрок заметил на этом ходу.
            int noticed = 0;
            for (int i = 0; i < count; i++)
            {
                int t = _accessible[i];
                int k = VisibleKind(t);
                bool completes = k >= 0 && _state.GetTrayCountOfKind(k) == 2;
                double chance = completes ? _profile.NoticeCompletingChance : _profile.NoticeChance;
                if (NextDouble(ref rng) < chance) _candidates[noticed++] = t;
            }
            if (noticed == 0)
            {
                Array.Copy(_accessible, _candidates, count);
                noticed = count;
            }

            for (int i = 0; i < noticed; i++) _scores[i] = Score(_candidates[i], trayCount, capacity);

            // Небрежный ход: случайная замеченная плитка, но не та, что очевидно переполняет лоток.
            if (NextDouble(ref rng) < _profile.CarelessChance)
            {
                int safe = 0;
                for (int i = 0; i < noticed; i++)
                {
                    if (_scores[i] > ScoreFatal) safe++;
                }
                if (safe > 0)
                {
                    int pick = (int)(rng.Next() % (ulong)safe);
                    for (int i = 0; i < noticed; i++)
                    {
                        if (_scores[i] <= ScoreFatal) continue;
                        if (pick-- == 0) return _candidates[i];
                    }
                }
            }

            int best = int.MinValue, bestCount = 0;
            for (int i = 0; i < noticed; i++)
            {
                if (_scores[i] > best)
                {
                    best = _scores[i];
                    bestCount = 1;
                }
                else if (_scores[i] == best) bestCount++;
            }
            int choice = (int)(rng.Next() % (ulong)bestCount);
            for (int i = 0; i < noticed; i++)
            {
                if (_scores[i] != best) continue;
                if (choice-- == 0) return _candidates[i];
            }
            return _candidates[0];
        }

        /// <summary>Оценка хода только по видимому: лоток, виды доступных плиток, что откроется под плиткой.</summary>
        private int Score(int tile, int trayCount, int capacity)
        {
            int kind = VisibleKind(tile);
            if (kind < 0) return 0; // вид не виден — бот такой плиткой не жертвует и не дорожит
            int inTray = _state.GetTrayCountOfKind(kind);
            if (_state.HasIntactIce(tile)) return 50 + 20 * inTray; // разбить лёд — лоток не меняется
            if (inTray == 2) return ScoreComplete;
            if (trayCount + 1 >= capacity) return ScoreFatal;

            int otherAccessible = _accessibleOfKind[kind] - 1;
            int need = 2 - inTray;
            int score = otherAccessible >= need ? 500 + 50 * inTray : 100 + 60 * inTray + 20 * otherAccessible;

            // Что откроется: плитки, которые перекрывает только эта.
            ReadOnlySpan<int> covered = _board.GetCovered(tile);
            for (int c = 0; c < covered.Length; c++)
            {
                int u = covered[c];
                if (!_state.IsOnBoard(u) || _state.GetCoverCount(u) != 1) continue;
                int uk = VisibleKind(u);
                if (uk < 0) score += 3;
                else if (uk == kind) score += 40;
                else if (_state.GetTrayCountOfKind(uk) > 0) score += 30;
                else score += 5;
            }

            // Лоток наполняется — новый вид начинать не хочется.
            if (inTray == 0 && trayCount > 2) score -= 25 * (trayCount - 2);
            return score;
        }

        private static double NextDouble(ref SplitMix64 rng) => (rng.Next() >> 11) * (1.0 / (1UL << 53));
    }
}
