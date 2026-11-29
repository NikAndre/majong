using System.Collections;
using NUnit.Framework;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace TileMatch.Game.Tests
{
    /// <summary>
    /// GC.Alloc в кадрах анимации (P1-2 QA 2026-11-28-prototype-scene) на настоящей сцене Prototype.unity
    /// с ассетом настроек: тапы и все кадры после них — полёт, сдвиг лотка, сгорание, открытие, переворот —
    /// до конца анимаций.
    ///
    /// Как меряем. Recorder «GC.Alloc» по кадрам в редакторе видит аллокации в КАЖДОМ кадре, даже без тапов и
    /// анимаций (редактор и раннер тестов на основном потоке; фон печатается в лог). Поэтому кадровый Recorder
    /// здесь только справочный. Утверждение — на точном замере: каждый кадр код наших MonoBehaviour
    /// (PrototypeApp.Tick и TileView.Tick всех плиток — ровно то, что зовут их Update) прогоняется ещё раз
    /// под AllocatingGCMemoryConstraint. Прогрев — партия целиком; отрицательный контроль — заведомая
    /// аллокация в том же замере.
    /// </summary>
    public sealed class AnimationFrameAllocationTests
    {
        private const string ScenePath = "Assets/Scenes/Prototype.unity";
        private const string LevelIndexKey = "prototype.levelIndex";
        private const int DenseLevelIndex = 19; // main-0020: слои, открытия, сдвиги, переполнение

        private static object _sink;

        private sealed class FrameProbe
        {
            public PrototypeApp App;
            public TileView[] Views;
            public bool AllocateOnPurpose;

            /// <summary>Один кадр нашего кода: то же, что вызывают Update у PrototypeApp и TileView.</summary>
            public void Frame()
            {
                App.Tick();
                float now = Time.time;
                for (int i = 0; i < Views.Length; i++) Views[i].Tick(now);
                if (AllocateOnPurpose) _sink = new object[4];
            }
        }

        [UnityTest]
        public IEnumerator AnimationFrames_DoNotAllocate()
        {
#if UNITY_EDITOR
            int savedIndex = PlayerPrefs.GetInt(LevelIndexKey, 0);
            PlayerPrefs.SetInt(LevelIndexKey, DenseLevelIndex);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            PlayerPrefs.SetInt(LevelIndexKey, savedIndex);
            yield return null;
            yield return null;

            var app = Object.FindAnyObjectByType<PrototypeApp>();
            var presenter = Object.FindAnyObjectByType<LevelPresenter>();
            Assert.That(app, Is.Not.Null);
            Assert.That(presenter, Is.Not.Null, "PrototypeApp не стартовал (нет ViewSettings?)");
            Assert.That(presenter.Settings, Is.SameAs(app.Settings));
            Assert.That(presenter.Settings.name, Is.EqualTo("PrototypeViewSettings"), "сцена должна брать настройки из ассета");
            Assert.That(app.Pack, Is.Not.Null, "в сцене назначен пак");
            Assert.That(presenter.Skin.IsFromPack, Is.True, "иконки и цвета — из пака, а не заглушки");

            var level = presenter.State.Board.Level;
            int n = presenter.State.Board.TileCount;
            var buffer = new int[n];
            var probe = new FrameProbe { App = app, Views = new TileView[n] };
            for (int i = 0; i < n; i++) probe.Views[i] = presenter.GetTileView(i);
            TestDelegate frame = probe.Frame;
            var constraint = new AllocatingGCMemoryConstraint();

            var recorder = Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = true;

            // Прогрев: партия целиком со всеми анимациями, кадры тоже прогоняются через замер.
            var warm = new Counter();
            yield return Play(presenter, buffer, frame, constraint, recorder, warm);
            presenter.StartLevel(level);
            for (int i = 0; i < 3; i++) yield return null; // кадры загрузки уровня не меряем

            // Отрицательный контроль: заведомая аллокация в том же замере видна каждый раз.
            probe.AllocateOnPurpose = true;
            int control = 0;
            for (int i = 0; i < 5; i++)
            {
                if (constraint.ApplyTo(frame).IsSuccess) control++;
                yield return null;
            }
            probe.AllocateOnPurpose = false;
            Assert.That(control, Is.EqualTo(5), "замер не видит заведомую аллокацию — проверка ничего не доказывает");

            // Справочно: фон кадрового Recorder без тапов и анимаций.
            long idleSamples = 0;
            int idleFrames = 0;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                idleSamples += recorder.sampleBlockCount;
                if (recorder.sampleBlockCount > 0) idleFrames++;
            }

            var measured = new Counter();
            yield return Play(presenter, buffer, frame, constraint, recorder, measured);
            recorder.enabled = false;

            TestContext.WriteLine(
                $"ALLOC frames: наш код — кадров с аллокацией {measured.AllocatingFrames} из {measured.Frames} " +
                $"(тапов {measured.Taps}, итог {presenter.State.Status}); контроль {control} из 5. " +
                $"Справочно, Recorder по кадру целиком: фон {idleFrames}/20 кадров, в среднем {idleSamples / 20f:F1} аллокаций (вне нашего кода)");
            Assert.That(measured.Frames, Is.GreaterThan(20), "мало кадров анимации — замер пустой");
            Assert.That(measured.AllocatingFrames, Is.LessThanOrEqualTo(1),
                $"кадров анимации с аллокацией {measured.AllocatingFrames} из {measured.Frames}");

            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(ScenePath));
#else
            Assert.Ignore("Только в редакторе");
            yield break;
#endif
        }

        private sealed class Counter
        {
            public int Taps;
            public int Frames;
            public int AllocatingFrames;
        }

        // Recorder.Get("GC.Alloc") — общий объект с AllocatingGCMemoryConstraint (тот его включает и выключает),
        // поэтому во время точного замера кадровую статистику не читаем.

        /// <summary>
        /// Тапы до конца партии; после каждого тапа — все кадры до конца анимаций, каждый кадр нашего кода под замером.
        /// Кадры после конца партии (экран результата) не меряются: это уже не ход и не анимация хода.
        /// </summary>
        private static IEnumerator Play(LevelPresenter presenter, int[] buffer, TestDelegate frame,
            AllocatingGCMemoryConstraint constraint, Recorder recorder, Counter counter)
        {
            GameState s = presenter.State;
            while (s.Status == GameStatus.Playing && counter.Taps < 300)
            {
                int n = s.CopyAccessibleTiles(buffer);
                int best = buffer[0], bestCount = -1;
                for (int i = 0; i < n; i++)
                {
                    int c = s.GetTrayCountOfKind(s.Board.GetKind(buffer[i]));
                    if (c > bestCount)
                    {
                        bestCount = c;
                        best = buffer[i];
                    }
                }
                presenter.HandlePointerDown(presenter.GetBoardTilePosition(best));
                counter.Taps++;
                do
                {
                    if (constraint.ApplyTo(frame).IsSuccess) counter.AllocatingFrames++;
                    counter.Frames++;
                    yield return null;
                } while (Time.time < presenter.AnimationEndTime + 0.05f && s.Status == GameStatus.Playing);
            }
        }
    }
}
