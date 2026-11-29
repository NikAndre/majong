using TileMatch.Core.Icons;
using TileMatch.Core.Rules;

namespace TileMatch.LevelTools.Solver
{
    /// <summary>
    /// «Случайный бот»: каждый ход — равновероятно любая доступная плитка (Core, <see cref="GameState.CopyAccessibleTiles"/>).
    /// Мера «можно ли выиграть, тапая что угодно». Для easy с 4-го уровня % его побед должен быть заметно ниже,
    /// чем у среднего (порог — docs/specs/level-tools.md). Без бустеров и второго шанса. Детерминирован по (id, партия).
    /// </summary>
    public sealed class RandomBot
    {
        public const string Version = "rnd-1";

        private readonly GameState _state;
        private readonly int[] _accessible;

        public RandomBot(Board board)
        {
            _state = new GameState(board);
            _accessible = new int[board.TileCount];
        }

        public BotRunResult Run(string levelId, int games = AveragePlayerBot.DefaultGames)
        {
            var result = new BotRunResult();
            for (int g = 0; g < games; g++)
            {
                // Другая «соль», чтобы партии не совпадали по ГПСЧ со средним ботом.
                var rng = new SplitMix64(AveragePlayerBot.GameSeed(levelId, g) ^ 0xD1B54A32D192ED03UL);
                _state.Reset();
                while (_state.Status == GameStatus.Playing)
                {
                    int count = _state.CopyAccessibleTiles(_accessible);
                    if (count == 0) break;
                    _state.Tap(_accessible[(int)(rng.Next() % (ulong)count)]);
                }
                result.Games++;
                if (_state.Status == GameStatus.Won) result.Wins++;
                else if (_state.LossReason == LossReason.Deadlock) result.DeadlockLosses++;
                else result.OverflowLosses++;
            }
            return result;
        }
    }
}
