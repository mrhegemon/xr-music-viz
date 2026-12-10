using System;
using System.IO;
using XrMusicViz.Core;

namespace XrMusicViz.EngineFreeChecks
{
    static class Program
    {
        static int Main()
        {
            string root = FindRepoRoot();
            string appPath = Path.Combine(root, "Assets", "XrMusicViz", "Runtime", "App", "MusicVizApp.cs");
            string source = File.ReadAllText(appPath);
            VisualCatalogChecks.Run(source);
            CoreChecks.Run();
            MusicReadoutChecks.Run();
            string scene = File.ReadAllText(Path.Combine(root, "Assets", "Scenes", "Main.unity"));
            DemoTracks.ValidateBundle(root, scene);
            StoreSubmissionChecks.Run(root);
            Console.WriteLine("visual catalog checks passed: " + VisualCatalogContract.Count + " visuals");
            Console.WriteLine("music readout checks passed");
            Console.WriteLine("sample tracks kept for local/dev: " + DemoTracks.All.Length);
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
