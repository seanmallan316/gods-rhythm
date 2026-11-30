using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// One-click Windows player build of the prototype island, into Builds/Windows next to Assets.
    /// Logs one summary line ("[God's Rhythm] Player build: ...") with the result, size and time, so a
    /// build can be checked from the Console or the Editor log.
    /// </summary>
    public static class GodsRhythmPlayerBuild
    {
        public const string OutDir = "Builds/Windows";
        public const string ExeName = "GodsRhythm.exe";

        [MenuItem("God's Rhythm/Build Windows Player", priority = 20)]
        public static void BuildWindows()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[God's Rhythm] Player build: stop Play mode first."); return; }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PrototypeSceneBuilder.ScenePath) == null)
            {
                Debug.LogError("[God's Rhythm] Player build: no prototype island scene yet. Run God's Rhythm/Build Prototype Island first.");
                return;
            }
            Directory.CreateDirectory(OutDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { PrototypeSceneBuilder.ScenePath },
                locationPathName = Path.Combine(OutDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string line = string.Format("[God's Rhythm] Player build: {0} in {1:0}s, {2:0.0} MB, {3} errors, {4} warnings -> {5}",
                s.result, s.totalTime.TotalSeconds, s.totalSize / (1024.0 * 1024.0), s.totalErrors, s.totalWarnings, Path.GetFullPath(options.locationPathName));
            if (s.result == BuildResult.Succeeded) Debug.Log(line); else Debug.LogError(line);
        }
    }
}
