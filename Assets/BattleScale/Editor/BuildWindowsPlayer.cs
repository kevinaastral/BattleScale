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
            string output = Environment.GetEnvironmentVariable("BATTLESCALE_PLAYER_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = Path.GetFullPath("Builds/Windows/BattleScale.exe");

            output = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Battlefield.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows build ended with {report.summary.result}.");

            Debug.Log($"Windows player written to {output} ({report.summary.totalSize} bytes).");
        }
    }
}
