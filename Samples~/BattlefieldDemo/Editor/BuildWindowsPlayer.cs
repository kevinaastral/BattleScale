using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BattleScale.Editor
{
    public static class BuildWindowsPlayer
    {
        public static void Build()
        {
            bool enableFrameTimingStats = Array.IndexOf(Environment.GetCommandLineArgs(), "-buildEnableFrameTimingStats") >= 0;
            bool previousFrameTimingStats = PlayerSettings.enableFrameTimingStats;
            string output = Environment.GetEnvironmentVariable("BATTLESCALE_PLAYER_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = GetCommandLineOutput();
            if (string.IsNullOrWhiteSpace(output))
                output = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Builds", "Windows", "BattleScale.exe");

            output = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { FindBattlefieldScene() },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            };
            try
            {
                if (enableFrameTimingStats)
                    PlayerSettings.enableFrameTimingStats = true;
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Windows build ended with {report.summary.result}.");

                Debug.Log($"Windows player written to {output} ({report.summary.totalSize} bytes). Frame Timing Stats: {enableFrameTimingStats}.");
            }
            finally
            {
                if (enableFrameTimingStats)
                    PlayerSettings.enableFrameTimingStats = previousFrameTimingStats;
            }
        }

        private static string GetCommandLineOutput()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-buildOutput")
                    return args[i + 1];
            return null;
        }

        private static string FindBattlefieldScene()
        {
            foreach (string guid in AssetDatabase.FindAssets("Battlefield t:Scene"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == "Battlefield" &&
                    path.StartsWith("Assets/Samples/BattleScale/", StringComparison.Ordinal) &&
                    path.Contains("/Battlefield Demo/Scenes/"))
                    return path;
            }

            throw new BuildFailedException("Import the BattleScale Battlefield Demo sample into Assets/Samples first.");
        }
    }
}
