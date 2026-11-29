using System.Collections;
using System.IO;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace TileMatch.Game.Tests
{
    /// <summary>
    /// PlayMode: уровень 1 проходится тапами через отображение (попадание по экрану → Core → события → анимации),
    /// и тап через LevelPresenter (с анимациями TileView) не аллоцирует.
    /// </summary>
    public sealed class PrototypePlayTests
    {
        private GameObject _camera;
        private LevelPresenter _presenter;
        private GameStatus? _finished;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("TestCamera");
            var cam = _camera.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 10f;
            _camera.transform.position = new Vector3(0f, 0f, -10f);

            var settings = ScriptableObject.CreateInstance<ViewSettings>();
            _presenter = new GameObject("Level").AddComponent<LevelPresenter>();
            _finished = null;
            _presenter.Init(settings, StubSprites.Create(), cam, (status, delay) => _finished = status);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_presenter.gameObject);
            Object.Destroy(_camera);
        }

        private static LevelDefinition LoadLevel(string id)
        {
            string path = Path.Combine(Application.dataPath, "Levels", "Main", id + ".json");
            LevelLoadResult r = LevelLoader.Load(File.ReadAllText(path));
            Assert.That(r.IsLoaded, r.ToString());
            return r.Level;
        }

        /// <summary>Доступная плитка: сначала вид, который уже есть в лотке.</summary>
        private int PickTile(int[] buffer)
        {
            GameState s = _presenter.State;
            int n = s.CopyAccessibleTiles(buffer);
            int best = -1, bestCount = -1;
            for (int i = 0; i < n; i++)
            {
                int c = s.GetTrayCountOfKind(s.Board.GetKind(buffer[i]));
                if (c > bestCount)
                {
                    bestCount = c;
                    best = buffer[i];
                }
            }
            return best;
        }

        [UnityTest]
        public IEnumerator Level1_PlayedToWin_ByScreenTaps()
        {
            _presenter.StartLevel(LoadLevel("main-0001"));
            GameState s = _presenter.State;
            var buffer = new int[s.Board.TileCount];
            int taps = 0;
            while (s.Status == GameStatus.Playing && taps < 600)
            {
                int t = PickTile(buffer);
                Assert.That(t, Is.GreaterThanOrEqualTo(0), "нет доступной плитки в Playing");
                bool ice = s.HasIntactIce(t);
                _presenter.HandlePointerDown(_presenter.GetBoardTilePosition(t));
                taps++;
                if (ice) Assert.That(s.HasIntactIce(t), Is.False, $"тап {taps}: по плитке {t} не попали");
                else Assert.That(s.IsOnBoard(t), Is.False, $"тап {taps}: по плитке {t} не попали");
                yield return null;
            }

            Assert.That(s.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(_finished, Is.EqualTo(GameStatus.Won), "отображение получило OnWon");

            yield return new WaitForSeconds(1f); // догорают последние тройки
            for (int t = 0; t < s.Board.TileCount; t++)
                Assert.That(_presenter.GetTileView(t).gameObject.activeSelf, Is.False, $"плитка {t} не исчезла после сгорания");
        }

        /// <summary>
        /// Примеры спецификации с механиками (лёд, «?», замки, заказ) и плотный уровень пилы открываются и играются
        /// через отображение до конца партии без ошибок в логе (ошибка в логе роняет UnityTest).
        /// </summary>
        [UnityTest]
        public IEnumerator MechanicsExamples_PlayThroughView()
        {
            string examples = Path.Combine(Application.dataPath, "..", "..", "docs", "specs", "examples");
            string[] files =
            {
                Path.Combine(examples, "03-january-ice-hidden.json"),
                Path.Combine(examples, "04-order-lock.json"),
                Path.Combine(Application.dataPath, "Levels", "Main", "main-0020.json")
            };
            foreach (string file in files)
            {
                LevelLoadResult r = LevelLoader.Load(File.ReadAllText(file));
                Assert.That(r.IsLoaded, file + ": " + r);
                _finished = null;
                _presenter.StartLevel(r.Level);
                GameState s = _presenter.State;
                var buffer = new int[s.Board.TileCount];
                int taps = 0;
                while (s.Status == GameStatus.Playing && taps < 600)
                {
                    int t = PickTile(buffer);
                    _presenter.HandlePointerDown(_presenter.GetBoardTilePosition(t));
                    taps++;
                    yield return null;
                }
                // Переполнение: отображение ждёт решения игрока (экран спасения в PrototypeApp), здесь — отказ.
                if (s.Status == GameStatus.Overflow) _presenter.DeclineRescue();
                Assert.That(s.Status, Is.EqualTo(GameStatus.Won).Or.EqualTo(GameStatus.Lost), file);
                Assert.That(_finished, Is.EqualTo(s.Status), file + ": отображение получило конец партии");
                TestContext.WriteLine($"{Path.GetFileName(file)}: {s.Status} за {taps} тапов");
                yield return new WaitForSeconds(0.6f);
            }
        }

        [UnityTest]
        public IEnumerator Taps_ThroughPresenter_DoNotAllocate()
        {
            // Уровень 1 (победа) и плотный уровень пилы (лоток, сдвиги, открытия, возможно переполнение).
            string[] ids = { "main-0001", "main-0020" };
            var constraint = new AllocatingGCMemoryConstraint();
            foreach (string id in ids)
            {
                LevelDefinition level = LoadLevel(id);
                var buffer = new int[level.Tiles.Count];

                // Прогрев: партия целиком, все ветки (полёт, сдвиг, сгорание, открытие, конец партии).
                _presenter.StartLevel(level);
                while (_presenter.State.Status == GameStatus.Playing)
                {
                    _presenter.HandlePointerDown(_presenter.GetBoardTilePosition(PickTile(buffer)));
                    yield return null;
                }

                _presenter.StartLevel(level);
                int taps = 0, allocating = 0;
                while (_presenter.State.Status == GameStatus.Playing)
                {
                    Vector3 position = _presenter.GetBoardTilePosition(PickTile(buffer));
                    TestDelegate tap = () => _presenter.HandlePointerDown(position); // замыкание создаётся до замера
                    if (constraint.ApplyTo(tap).IsSuccess) allocating++;
                    taps++;
                    yield return null;
                }
                TestContext.WriteLine($"ALLOC presenter {id}: тапов с аллокацией {allocating} из {taps}, итог {_presenter.State.Status}");
                Assert.That(allocating, Is.LessThanOrEqualTo(1), $"{id}: тапов с аллокацией {allocating} из {taps}");
                if (id == "main-0001") Assert.That(_presenter.State.Status, Is.EqualTo(GameStatus.Won));
                yield return new WaitForSeconds(0.6f);
            }
        }
    }
}
