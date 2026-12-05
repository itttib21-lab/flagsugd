using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ToiletCity.Editor
{
    public static class BuildStandalone
    {
        private const string WindowsOutputPath = "Build/Windows/ToiletCity.exe";

        [MenuItem("Toilet City/Build Windows x64", priority = 0)]
        public static void BuildWindows()
        {
            BuildWindows(WindowsOutputPath);
        }

        public static void BuildWindows(string outputPath)
        {
            Scene[] enabledScenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .ToArray();

            if (enabledScenes.Length == 0)
            {
                const string arenaScene = "Assets/Scenes/Arena.unity";
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(arenaScene, true)
                };
                enabledScenes = EditorBuildSettings.scenes;
            }

            string absoluteOutputPath = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absoluteOutputPath));

            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = enabledScenes.Select(scene => scene.path).ToArray(),
                locationPathName = absoluteOutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log($"Building Toilet City for Windows x64: {absoluteOutputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildResult result = report.summary.result;

            if (result != BuildResult.Succeeded)
            {
                Debug.LogError($"Toilet City build failed: {result}");
                return;
            }

            Debug.Log($"Toilet City build succeeded: {absoluteOutputPath}");
            EditorUtility.RevealInFinder(absoluteOutputPath);
        }
    }
}
