using System;
using System.IO;
using System.Linq;
using TileMatch.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TileMatch.EditorTools
{
    /// <summary>
    /// Сцена прототипа и сборка APK.
    /// Из командной строки (пути абсолютные, редактор закрыт):
    ///   Unity.exe -batchmode -quit -projectPath game -buildTarget Android -executeMethod TileMatch.EditorTools.PrototypeBuild.SetupScene -logFile ...
    ///   Unity.exe -batchmode -quit -projectPath game -buildTarget Android -executeMethod TileMatch.EditorTools.PrototypeBuild.BuildDevelopmentApk -logFile ...
    ///   (замер размера: ...PrototypeBuild.BuildReleaseApkForSizeCheck)
    /// </summary>
    public static class PrototypeBuild
    {
        public const string ScenePath = "Assets/Scenes/Prototype.unity";
        private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SettingsPath = "Assets/Scenes/PrototypeViewSettings.asset";
        private const string LevelsFolder = "Assets/Levels/Main";
        private const string ApkPath = "Builds/Android/tilematch-prototype-dev.apk";
        private const string ReleaseApkPath = "Builds/Android/tilematch-prototype-release-sizecheck.apk";

        /// <summary>
        /// Собрать сцену прототипа из шаблонной (камера URP 2D и Global Light 2D) и подставить уровни.
        /// Повторный запуск безопасен: обновляет список уровней.
        /// </summary>
        [MenuItem("Tile Match/Prototype/Собрать сцену")]
        public static void SetupScene()
        {
            // Паки: проверить и собрать PackDefinition (прототипный режим — без фона можно).
            // Пак сцены — первый собранный по алфавиту папок; путь, а не ссылка: OpenScene ниже выгрузит объекты.
            string packPath = null;
            foreach (PackImportResult r in PackImporter.ImportAll(PackImportOptions.Prototype))
            {
                if (!r.Success) throw new InvalidOperationException("Пак " + r.Folder + " не собран, см. лог");
                if (packPath == null) packPath = AssetDatabase.GetAssetPath(r.Definition);
            }

            if (!File.Exists(ScenePath))
            {
                if (!AssetDatabase.CopyAsset(TemplateScenePath, ScenePath))
                    throw new InvalidOperationException("Не удалось скопировать " + TemplateScenePath);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Настройки грузим ПОСЛЕ открытия сцены: OpenScene(Single) выгружает неиспользуемые ассеты,
            // и загруженная раньше ссылка становится «фальшивым null» — так и получился {fileID: 0} (P1-1 QA 28.11).
            var settings = AssetDatabase.LoadAssetAtPath<ViewSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<ViewSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            var app = UnityEngine.Object.FindAnyObjectByType<PrototypeApp>();
            if (app == null)
            {
                var go = new GameObject("App");
                app = go.AddComponent<PrototypeApp>();
            }

            TextAsset[] levels = AssetDatabase.FindAssets("t:TextAsset", new[] { LevelsFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                .ToArray();

            var so = new SerializedObject(app);
            so.FindProperty("_settings").objectReferenceValue = settings;
            so.FindProperty("_pack").objectReferenceValue = packPath != null ? AssetDatabase.LoadAssetAtPath<PackDefinition>(packPath) : null;
            SerializedProperty list = so.FindProperty("_levels");
            list.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            // Проверка: ссылка на настройки действительно записана в сцену (P1-1 QA 28.11).
            if (app.Settings != settings || !File.ReadAllText(ScenePath).Contains(AssetDatabase.AssetPathToGUID(SettingsPath)))
                throw new InvalidOperationException("В сцене не сохранилась ссылка на " + SettingsPath);
            Debug.Log($"[PrototypeBuild] Сцена {ScenePath}: уровней {levels.Length}, пак {(app.Pack != null ? app.Pack.Id : "нет (заглушки)")}.");
        }

        /// <summary>Development-APK: IL2CPP, ARM64, только сцена прототипа. В batchmode при ошибке — код выхода 1.</summary>
        [MenuItem("Tile Match/Prototype/Собрать APK (development)")]
        public static void BuildDevelopmentApk() => BuildApk(ApkPath, BuildOptions.Development);

        /// <summary>
        /// Release-APK только для замера размера против бюджета 80 МБ (development-сборка несёт отладочный libil2cpp).
        /// Подпись — отладочный ключ Unity; в стор не идёт.
        /// </summary>
        [MenuItem("Tile Match/Prototype/Собрать APK (release, замер размера)")]
        public static void BuildReleaseApkForSizeCheck() => BuildApk(ReleaseApkPath, BuildOptions.None);

        private static void BuildApk(string apkPath, BuildOptions buildOptions)
        {
            try
            {
                var android = NamedBuildTarget.Android;
                if (PlayerSettings.GetScriptingBackend(android) != ScriptingImplementation.IL2CPP)
                    throw new InvalidOperationException("Android: scripting backend не IL2CPP (ProjectSetup.Apply)");
                if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                    throw new InvalidOperationException("Android: архитектура не ARM64 (ProjectSetup.Apply)");
                if (!File.Exists(ScenePath))
                    throw new InvalidOperationException("Нет сцены " + ScenePath + " — сначала SetupScene");

                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory(Path.GetDirectoryName(apkPath));
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = buildOptions
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                long apkBytes = File.Exists(apkPath) ? new FileInfo(apkPath).Length : 0;
                Debug.Log($"[PrototypeBuild] {summary.result}: {summary.outputPath}, файл APK {apkBytes / 1e6:F1} МБ ({apkBytes} байт), " +
                          $"ошибок {summary.totalErrors}, предупреждений {summary.totalWarnings}, {summary.totalTime}");
                if (summary.result != BuildResult.Succeeded) Fail("сборка не удалась: " + summary.result);
            }
            catch (Exception e)
            {
                Debug.LogError("[PrototypeBuild] " + e);
                Fail(e.Message);
            }
        }

        private static void Fail(string message)
        {
            Debug.LogError("[PrototypeBuild] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
