using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace TileMatch.EditorTools
{
    /// <summary>
    /// Базовые настройки проекта по бюджетам из CLAUDE.md: Android 7.1+ (API 25 — минимум Unity 6.3), IL2CPP, ARM64,
    /// портрет, Force Text и видимые .meta. Повторный запуск безопасен.
    /// Из командной строки: -batchmode -quit -buildTarget Android -executeMethod TileMatch.EditorTools.ProjectSetup.Apply
    /// </summary>
    public static class ProjectSetup
    {
        [MenuItem("Tile Match/Применить настройки проекта")]
        public static void Apply()
        {
            var android = NamedBuildTarget.Android;

            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Android: IL2CPP, ARM64, minSdk 25, портрет; Force Text, Visible Meta Files.");
        }
    }
}
