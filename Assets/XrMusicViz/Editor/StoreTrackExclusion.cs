using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// The build callbacks also guard release players started directly from Unity.
    /// A failure leaves the source tree and local development files untouched.
    /// </summary>
    public sealed class StoreTrackExclusion : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public static BuildReport Build(BuildPlayerOptions options, bool developmentBuild)
        {
            if (developmentBuild != options.options.HasFlag(BuildOptions.Development))
                throw new BuildFailedException("The development flag must match the player build options.");

            if (RequiresValidation(options.options))
                options.options |= BuildOptions.DetailedBuildReport | BuildOptions.StrictMode;

            return BuildPipeline.BuildPlayer(options);
        }

        // Resolve this before platform-specific choices such as the iOS Xcode configuration.
        public static bool DevelopmentBuildRequested()
            => !StoreAudioPolicy.RequiresValidation(ReadFlag("-development", true), StoreBuildRequested());

        public static bool StoreBuildRequested() => ReadFlag(StoreAudioPolicy.StoreBuildArgument, false);

        static bool ReadFlag(string name, bool fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            bool? value = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) continue;
                if (value.HasValue || i + 1 == args.Length || (args[i + 1] != "0" && args[i + 1] != "1"))
                    throw new BuildFailedException($"Expected a single {name} 0 or {name} 1.");
                value = args[++i] == "1";
            }
            return value ?? fallback;
        }

        static bool RequiresValidation(BuildOptions options)
        {
            bool development = options.HasFlag(BuildOptions.Development);
            bool validate = StoreAudioPolicy.RequiresValidation(development, StoreBuildRequested());
            if (validate && (development || options.HasFlag(BuildOptions.AllowDebugging)))
                throw new BuildFailedException("Release players must disable development builds and script debugging.");
            return validate;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!RequiresValidation(report.summary.options)) return;
            try
            {
                string root = Directory.GetCurrentDirectory();
                StoreAudioPolicy.ValidateSources(root);
                VisualCatalogChecks.ValidateThumbnails(root);
                VisualCatalogChecks.ValidateAppSource(File.ReadAllText(
                    Path.Combine(root, "Assets", "XrMusicViz", "Runtime", "App", "MusicVizApp.cs")));
            }
            catch (Exception exception)
            {
                throw new BuildFailedException(exception);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (!RequiresValidation(report.summary.options)) return;
            try
            {
                StoreAudioPolicy.ValidatePackedAssets(PackedAssets(report));
                StoreAudioPolicy.ValidateArtifact(report.summary.outputPath);
                Debug.Log("Vibe Vision release audio checks passed for " + report.summary.outputPath);
            }
            catch (Exception exception)
            {
                throw new BuildFailedException(exception);
            }
        }

        static IEnumerable<(string path, bool isAudioClip)> PackedAssets(BuildReport report)
        {
            foreach (var pack in report.packedAssets)
            foreach (var item in pack.contents)
                yield return (item.sourceAssetPath, item.type == typeof(AudioClip));
        }
    }
}
