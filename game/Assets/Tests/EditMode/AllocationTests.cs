using NUnit.Framework;
using TileMatch.Core.Rules;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace TileMatch.Core.Tests
{
    /// <summary>
    /// Горячий путь без аллокаций: тап (лоток, сгорание, лёд, «?», замки, события), снимок и восстановление.
    /// Замер — AllocatingGCMemoryConstraint из Unity Test Framework (Recorder «GC.Alloc» текущего потока).
    ///
    /// Почему несколько замеров. Первый замер в сессии или фикстуре иногда видит аллокацию рантайма/Test Framework,
    /// которой нет в повторных (в т.ч. на пустой лямбде — наблюдалось у level-designer и у нас). Код Core
    /// детерминирован: настоящая аллокация в нём повторяется в каждом замере. Поэтому критерий —
    /// «не больше одного из N замеров прогретого кода с аллокацией» (P2-13), а отрицательный контроль доказывает,
    /// что замер в этом окружении вообще видит аллокации (иначе тест прошёл бы при любом коде).
    /// </summary>
    public sealed class AllocationTests
    {
        private const int Attempts = 5;

        // Статическое поле, чтобы компилятор не выкинул аллокацию в отрицательном контроле.
        private static object _sink;

        /// <summary>Сколько из N замеров увидели аллокацию.</summary>
        private static int CountAllocatingRuns(TestDelegate action, int attempts)
        {
            var constraint = new AllocatingGCMemoryConstraint();
            int allocating = 0;
            for (int i = 0; i < attempts; i++)
            {
                if (constraint.ApplyTo(action).IsSuccess) allocating++;
            }
            return allocating;
        }

        [Test]
        public void NegativeControl_AllocationIsDetected()
        {
            TestDelegate allocate = () => { _sink = new object(); };
            allocate();
            allocate();
            Assert.That(CountAllocatingRuns(allocate, Attempts), Is.EqualTo(Attempts),
                "замер не видит заведомую аллокацию — проверка «без аллокаций» в этом окружении ничего не доказывает");
            Assert.That(allocate, Is.AllocatingGCMemory());
        }

        private static void PlayGreedy(GameState g, int[] buffer)
        {
            for (int step = 0; step < 200 && g.Status == GameStatus.Playing; step++)
            {
                int n = g.CopyAccessibleTiles(buffer);
                if (n == 0) break;
                // Плитка вида, которого больше всего в лотке, иначе первая доступная.
                int best = buffer[0], bestCount = -1;
                for (int i = 0; i < n; i++)
                {
                    int c = g.GetTrayCountOfKind(g.Board.GetKind(buffer[i]));
                    if (c > bestCount)
                    {
                        bestCount = c;
                        best = buffer[i];
                    }
                }
                g.Tap(best);
            }
        }

        [TestCase(TestLevels.Example02)]
        [TestCase(TestLevels.Example03)]
        [TestCase(TestLevels.Example04)]
        public void TapSnapshotRestore_DoNotAllocate(string file)
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(file));
            var listener = new NullListener();
            g.Listener = listener;
            var buffer = new int[g.Board.TileCount];
            GameSnapshot start = g.CreateSnapshot();
            GameSnapshot mid = g.CreateSnapshot();
            var key = new ulong[g.StateKeyLength];

            void Run()
            {
                g.RestoreFrom(start);
                PlayGreedy(g, buffer);
                g.CaptureTo(mid);
                g.WriteStateKey(key);
                g.GetUncoveredQuarters(0);
                g.RestoreFrom(start);
                g.Reset();
                g.Tap(buffer[0]);
                g.Tap(-1);
            }

            // Прогрев без проверки: JIT, статика, первый вызов через делегат.
            TestDelegate run = Run;
            run();
            run();
            Assert.That(listener.Count, Is.GreaterThan(0), "партия должна дойти до событий");

            int allocating = CountAllocatingRuns(run, Attempts);
            TestContext.WriteLine($"ALLOC {file}: замеров с аллокацией {allocating} из {Attempts}");
            // P2-13 QA: не больше 1 из 5 — допускает наблюдавшийся флейк (1 из 5), но ловит аллокацию раз в 2–3 вызова.
            Assert.That(allocating, Is.LessThanOrEqualTo(1),
                $"аллокация в {allocating} из {Attempts} замеров — горячий путь аллоцирует");
        }
    }
}
