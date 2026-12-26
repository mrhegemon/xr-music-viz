using System;
using System.IO;
using XrMusicViz.Core;

namespace XrMusicViz.EngineFreeChecks
{
    static class Program
    {
        static int Main(string[] args)
        {
            string root = FindRepoRoot();
            string appPath = Path.Combine(root, "Assets", "XrMusicViz", "Runtime", "App", "MusicVizApp.cs");
            string source = File.ReadAllText(appPath);
            VisualCatalogChecks.Run(source);
            CoreChecks.Run();
            MusicReadoutChecks.Run();
            StoreAudioPolicyChecks.Run();
            StoreSubmissionChecks.Run(root);
            Console.WriteLine("visual catalog checks passed: " + VisualCatalogContract.Count + " visuals");
            Console.WriteLine("music readout checks passed");
            Console.WriteLine("release audio checks passed");
            if (args.Length != 0)
            {
                if (args.Length != 2 || args[0] != "--inspect")
                {
                    Console.Error.WriteLine("Usage: EngineFreeChecks [--inspect <player or package>]");
                    return 2;
                }
                StoreAudioPolicy.ValidateArtifact(args[1]);
                Console.WriteLine("artifact audio scan passed: " + args[1]);
            }
            Console.WriteLine("store submission checks passed");
            return 0;
        }

        static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "XrMusicViz", "Runtime", "App", "MusicVizApp.cs");
                if (File.Exists(candidate)) return dir.FullName;
                dir = dir.Parent;
            }

            dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "XrMusicViz", "Runtime", "App", "MusicVizApp.cs");
                if (File.Exists(candidate)) return dir.FullName;
                dir = dir.Parent;
            }

            throw new InvalidOperationException("Could not find the xr-music-viz repo root.");
        }
    }
}
