using System.Collections;
using System.IO;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TileMatch.Game.Tests
{
    /// <summary>
    /// Снимки поля и лотка на разных экранах для глазной проверки раскладки (16:9, 21:9 с вырезом, 4:3).
    /// Не входит в обычный прогон: запуск — -testFilter TileMatch.Game.Tests.ScreenCaptureTests.
    /// PNG — в game/Builds/screens (не в git). HUD (uGUI overlay) на снимок не попадает.
    /// </summary>
    [Explicit("Снимки для глазной проверки, запускать фильтром")]
    public sealed class ScreenCaptureTests
    {
        private static readonly (string name, int w, int h, int topInset, int bottomInset)[] Screens =
        {
            ("16x9", 1080, 1920, 0, 0),
            ("21x9-notch", 1080, 2520, 110, 60),
            ("4x3", 1536, 2048, 0, 0)
        };

        [UnityTest]
        public IEnumerator Capture()
        {
            string outDir = Path.Combine(Application.dataPath, "..", "Builds", "screens");
            Directory.CreateDirectory(outDir);
            var settings = ScriptableObject.CreateInstance<ViewSettings>();
            StubSprites sprites = StubSprites.Create();
            PackDefinition pack = null;
#if UNITY_EDITOR
            pack = UnityEditor.AssetDatabase.LoadAssetAtPath<PackDefinition>("Assets/Generated/Packs/NewYear/PackDefinition.asset");
#endif

            foreach (string id in new[] { "main-0001", "main-0020" })
            {
                foreach (var s in Screens)
                {
                    var rt = new RenderTexture(s.w, s.h, 24);
                    var camGo = new GameObject("CaptureCamera");
                    var cam = camGo.AddComponent<Camera>();
                    cam.orthographic = true;
                    cam.orthographicSize = 10f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = settings.Background;
                    cam.targetTexture = rt;
                    camGo.transform.position = new Vector3(0f, 0f, -10f);

                    var presenter = new GameObject("Level").AddComponent<LevelPresenter>();
                    presenter.Init(settings, sprites, cam, (st, d) => { });
                    presenter.SafeAreaOverride = new Rect(0, s.bottomInset, s.w, s.h - s.topInset - s.bottomInset);
                    string path = Path.Combine(Application.dataPath, "Levels", "Main", id + ".json");
                    LevelDefinition levelDef = LevelLoader.Load(File.ReadAllText(path)).Level;
                    cam.backgroundColor = pack != null ? pack.Dark : settings.Background;
                    presenter.StartLevel(levelDef, pack != null
                        ? LevelSkin.FromPack(pack, levelDef, sprites, settings, null)
                        : LevelSkin.FromStubs(sprites, settings, levelDef.Kinds.Count));

                    // Несколько ходов, чтобы в лотке были плитки и часть поля открылась.
                    GameState g = presenter.State;
                    var buffer = new int[g.Board.TileCount];
                    for (int i = 0; i < 4 && g.Status == GameStatus.Playing; i++)
                    {
                        int n = g.CopyAccessibleTiles(buffer);
                        presenter.HandlePointerDown(presenter.GetBoardTilePosition(buffer[n - 1]));
                        yield return new WaitForSeconds(0.45f);
                    }
                    yield return new WaitForSeconds(0.4f);

                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(s.w, s.h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, s.w, s.h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, $"{id}-{s.name}{(pack != null ? "-pack" : "")}.png"), tex.EncodeToPNG());

                    Object.Destroy(tex);
                    Object.Destroy(presenter.gameObject);
                    Object.Destroy(camGo);
                    rt.Release();
                    Object.Destroy(rt);
                    yield return null;
                }
            }
        }

        /// <summary>
        /// Снимки сцены с интерфейсом (uGUI рисуется в камеру): панель бустеров, экран переполнения, буфер второго шанса.
        /// PNG — game/Builds/screens/ui-*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureSceneUi()
        {
#if UNITY_EDITOR
            const int w = 1080, h = 1920;
            string outDir = Path.Combine(Application.dataPath, "..", "Builds", "screens");
            Directory.CreateDirectory(outDir);
            int saved = PlayerPrefs.GetInt("prototype.levelIndex", 0);
            PlayerPrefs.SetInt("prototype.levelIndex", 19);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Prototype.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            PlayerPrefs.SetInt("prototype.levelIndex", saved);
            yield return null;
            yield return null;

            var app = Object.FindAnyObjectByType<PrototypeApp>();
            LevelPresenter presenter = app.Presenter;
            Camera cam = Camera.main;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            var safe = new Rect(0, 0, w, h);
            presenter.SafeAreaOverride = safe;
            app.Hud.RenderToCamera(cam, new Vector2(w, h), safe);
            presenter.Relayout();
            yield return null;

            GameState s = presenter.State;
            var buffer = new int[s.Board.TileCount];
            // Несколько ходов «худшими» плитками — лоток наполняется, кнопки бустеров становятся доступны.
            for (int i = 0; i < 4; i++)
            {
                TapWorst(app, presenter, buffer);
                yield return new WaitForSeconds(0.4f);
            }
            Save(cam, rt, Path.Combine(outDir, "ui-panel.png"));

            for (int i = 0; i < 60 && s.Status == GameStatus.Playing; i++)
            {
                TapWorst(app, presenter, buffer);
                yield return new WaitForSeconds(0.05f);
            }
            float end = Time.time + 3f;
            while (!app.Hud.OverflowVisible && Time.time < end) yield return null;
            yield return null;
            Save(cam, rt, Path.Combine(outDir, "ui-overflow.png"));

            app.PressSecondChance();
            yield return new WaitForSeconds(0.8f);
            Save(cam, rt, Path.Combine(outDir, "ui-buffer.png"));

            cam.targetTexture = null;
            rt.Release();
            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath("Assets/Scenes/Prototype.unity"));
#else
            yield break;
#endif
        }

        private static void TapWorst(PrototypeApp app, LevelPresenter presenter, int[] buffer)
        {
            GameState s = presenter.State;
            int n = s.CopyAccessibleTiles(buffer);
            int pick = buffer[0], best = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                int c = s.GetTrayCountOfKind(s.GetKind(buffer[i]));
                if (c < best) { best = c; pick = buffer[i]; }
            }
            app.TapWorld(presenter.GetBoardTilePosition(pick));
        }

        private static void Save(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
