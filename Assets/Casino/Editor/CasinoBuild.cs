using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Analytics;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Casino
{
    public static class CasinoBuild
    {
        [MenuItem("Casino/Build Windows x64")]
        public static void Windows()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            const BuildTargetGroup targetGroup = BuildTargetGroup.Standalone;

            if (!BuildPipeline.IsBuildTargetSupported(targetGroup, target))
                throw new BuildFailedException("Install Windows Build Support for this Unity Editor in Unity Hub.");

            var scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();
            if (scenes.Length == 0)
                throw new BuildFailedException("Enable the Casino lobby scene in the build's scene list.");

            PlayerSettings.companyName = "MacauTableLab";
            PlayerSettings.productName = "Casino";
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = false; // The UI Toolkit shell handles Alt+Enter with text-focus guards.
            PlayerSettings.forceSingleInstance = false;
            AnalyticsSettings.initializeOnStartup = false;
            AnalyticsSettings.enabled = false;
            AssetDatabase.SaveAssets();

            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            var buildDirectory = Path.Combine(projectRoot, "Builds", "Windows");
            Directory.CreateDirectory(buildDirectory);
            var executable = Path.Combine(buildDirectory, "Casino.exe");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                target = target,
                targetGroup = targetGroup,
                locationPathName = executable,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded || !File.Exists(executable))
            {
                throw new BuildFailedException(
                    $"Windows build result: {report.summary.result} ({report.summary.totalErrors} errors). " +
                    $"Expected executable: {executable}");
            }

            Debug.Log($"Windows build succeeded: {executable}");
        }
    }
}
