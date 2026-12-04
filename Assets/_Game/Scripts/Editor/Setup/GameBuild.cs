using System;
using System.Collections.Generic;
using System.IO;
using JogoIncremental.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace JogoIncremental.Editor.Setup
{
    /// <summary>
    /// Remove assemblies exclusivos do MCP/NuGet do player standalone (evita vazamento de DLLs de editor no build).
    /// </summary>
    public sealed class McpOutOfPlayerBuild : IFilterBuildAssemblies
    {
        public int callbackOrder => 0;

        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
        {
            if (assemblies == null || assemblies.Length == 0)
                return assemblies;

            var kept = new List<string>(assemblies.Length);
            for (int i = 0; i < assemblies.Length; i++)
            {
                string asm = assemblies[i];
                if (!AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath(asm))
                    kept.Add(asm);
            }

            return kept.ToArray();
        }
    }

    /// <summary>
    /// Gerador reprodutível de builds standalone Windows64:
    /// - Builds/AiTester/JogoIncremental_AiTester.exe (com ALQUIMISTA_AI_TESTER e Mono2x rápido);
    /// - Builds/Release/JogoIncremental.exe (comercial limpo, sem código de piloto automático).
    /// </summary>
    public static class GameBuild
    {
        public const string ReleaseOutputFolder = "Builds/Release";
        public const string ReleaseFallbackOutputFolder = "Builds/Release_Atualizada";
        public const string ReleaseExeName = "JogoIncremental.exe";
        public const string ReleaseProductName = "JogoIncremental";

        [MenuItem("Tools/Jogo/Build/Build AI Tester")]
        public static void BuildAiTesterMenu()
        {
            BuildAiTesterInternal(fastScriptsOnly: false);
        }

        [MenuItem("Tools/Jogo/Build/Build AI Tester (Fast Scripts Only)")]
        public static void BuildAiTesterFastMenu()
        {
            BuildAiTesterInternal(fastScriptsOnly: true);
        }

        [MenuItem("Tools/Jogo/Build/Build Release")]
        public static void BuildReleaseMenu()
        {
            BuildReleaseInternal();
        }

        public static void BuildAiTesterBatch()
        {
            bool ok = BuildAiTesterInternal(fastScriptsOnly: false);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BuildAiTesterFastBatch()
        {
            bool ok = BuildAiTesterInternal(fastScriptsOnly: true);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BuildReleaseBatch()
        {
            bool ok = BuildReleaseInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool BuildAiTesterInternal(bool fastScriptsOnly)
        {
            string exePath = Path.Combine(AiTesterBuildRules.OutputFolder, AiTesterBuildRules.ExeName);
            bool canScriptsOnly = fastScriptsOnly && File.Exists(exePath);
            BuildOptions opts = canScriptsOnly
                ? (BuildOptions.Development | BuildOptions.BuildScriptsOnly)
                : (BuildOptions.Development | BuildOptions.CompressWithLz4);

            return RunStandaloneBuild(
                outputFolder: AiTesterBuildRules.OutputFolder,
                exeName: AiTesterBuildRules.ExeName,
                productName: AiTesterBuildRules.ProductName,
                buildOptions: opts,
                extraDefines: AiTesterBuildRules.AiTesterExtraDefines(),
                useMonoBackend: true);
        }

        static bool BuildReleaseInternal()
        {
            string targetFolder = IsBuildFolderLockedByRunningGame(ReleaseOutputFolder, ReleaseExeName)
                ? ReleaseFallbackOutputFolder
                : ReleaseOutputFolder;

            if (targetFolder != ReleaseOutputFolder)
                Debug.LogWarning($"[GameBuild] {ReleaseOutputFolder}/{ReleaseExeName} está em execução; gerando Release limpa em {targetFolder}/{ReleaseExeName}.");

            return RunStandaloneBuild(
                outputFolder: targetFolder,
                exeName: ReleaseExeName,
                productName: ReleaseProductName,
                buildOptions: BuildOptions.CompressWithLz4,
                extraDefines: AiTesterBuildRules.ReleaseExtraDefines(),
                useMonoBackend: false);
        }

        static bool IsBuildFolderLockedByRunningGame(string folder, string exeName)
        {
            string exePath = Path.Combine(folder, exeName);
            if (!File.Exists(exePath))
                return false;
            try
            {
                using (File.Open(exePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                string burstDll = Path.Combine(folder, "JogoIncremental_Data", "Plugins", "x86_64", "lib_burst_generated.dll");
                if (File.Exists(burstDll))
                {
                    using (File.Open(burstDll, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                }
                return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        static bool RunStandaloneBuild(
            string outputFolder,
            string exeName,
            string productName,
            BuildOptions buildOptions,
            string[] extraDefines,
            bool useMonoBackend)
        {
            BasementSliceSetup.EnsureScenesBuilt();

            bool prevRunInBackground = PlayerSettings.runInBackground;
            string prevProductName = PlayerSettings.productName;
            ScriptingImplementation prevBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);

            try
            {
                Directory.CreateDirectory(outputFolder);
                string locationPath = Path.Combine(outputFolder, exeName);

                PlayerSettings.runInBackground = true;
                PlayerSettings.productName = productName;
                if (useMonoBackend)
                    PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

                string[] scenes = CollectEnabledBuildScenePaths();
                var playerOptions = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = locationPath,
                    target = BuildTarget.StandaloneWindows64,
                    options = buildOptions,
                    extraScriptingDefines = extraDefines,
                };

                BuildReport report = BuildPipeline.BuildPlayer(playerOptions);
                bool ok = report.summary.result == BuildResult.Succeeded;

                if (ok)
                {
                    Debug.Log($"[GameBuild] Build concluída com sucesso: {locationPath} ({report.summary.totalSize} bytes)");
                }
                else
                {
                    Debug.LogError($"[GameBuild] Build falhou: {locationPath} | resultado={report.summary.result} | erros={report.summary.totalErrors}");
                }

                return ok;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return false;
            }
            finally
            {
                PlayerSettings.runInBackground = prevRunInBackground;
                PlayerSettings.productName = prevProductName;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, prevBackend);
            }
        }

        static string[] CollectEnabledBuildScenePaths()
        {
            EditorBuildSettingsScene[] configured = EditorBuildSettings.scenes;
            var paths = new List<string>(configured.Length);
            for (int i = 0; i < configured.Length; i++)
            {
                if (configured[i].enabled && !string.IsNullOrEmpty(configured[i].path))
                    paths.Add(configured[i].path);
            }
            return paths.ToArray();
        }
    }
}
