using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LineBattle.EditorTools
{
    /// <summary>
    /// Windows / Mac の Standalone ビルド。成果物は Build/（git には入れない）。
    /// メニュー: LineBattle/ビルド/…
    /// バッチ: -executeMethod LineBattle.EditorTools.BuildScript.BuildWindows（BuildMac / BuildAll）
    /// 出力先は環境変数 LBP_BUILD_DIR で変えられる（既定はプロジェクト直下の Build/）。
    /// </summary>
    public static class BuildScript
    {
        public const string ProductName = "LineBattlePuzzle";

        [MenuItem("LineBattle/ビルド/Windows (x64)")]
        public static void BuildWindows() => Run(BuildTarget.StandaloneWindows64, Path.Combine("Windows", ProductName + ".exe"));

        [MenuItem("LineBattle/ビルド/Mac")]
        public static void BuildMac() => Run(BuildTarget.StandaloneOSX, Path.Combine("Mac", ProductName + ".app"));

        [MenuItem("LineBattle/ビルド/Windows と Mac")]
        public static void BuildAll()
        {
            BuildWindows();
            BuildMac();
        }

        private static string OutputRoot()
        {
            var dir = Environment.GetEnvironmentVariable("LBP_BUILD_DIR");
            return string.IsNullOrEmpty(dir) ? Path.Combine(Directory.GetCurrentDirectory(), "Build") : dir;
        }

        private static void Run(BuildTarget target, string relative)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { ProjectSetup.ScenePath };
            var path = Path.Combine(OutputRoot(), relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            Debug.Log($"[LineBattle] build {target}: {sum.result} errors={sum.totalErrors} warnings={sum.totalWarnings} " +
                      $"size={sum.totalSize / (1024 * 1024)}MB time={sum.totalTime.TotalSeconds:0.0}s path={path}");
            if (sum.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
