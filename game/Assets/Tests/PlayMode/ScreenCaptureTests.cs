using System.Collections;
using System.IO;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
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
    }
}
