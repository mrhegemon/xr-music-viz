// From the repo root: dotnet run --project tools/PlayerChecks
// Check the code selected by C# preprocessing. Unity compilation and device tests are separate.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

const string project = "Assets/XrMusicViz";
const string xr = "VIBEVIZ_ANDROID_XR";

static SyntaxNode Parse(string path, params string[] symbols)
{
    var options = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols);
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), options, path);
    foreach (var error in tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
        throw new InvalidOperationException(error.ToString());
    return tree.GetRoot();
}

// The XR marker belongs in the shared APK/AAB options, outside either format's conditional.
foreach (string path in Directory.GetFiles(project + "/Editor", "*Build.cs"))
{
    var markers = Parse(path, "UNITY_EDITOR").DescendantNodes().OfType<AssignmentExpressionSyntax>()
        .Where(a => a.Left.ToString() == "extraScriptingDefines" && a.Right.DescendantTokens().Any(t => t.ValueText == xr))
        .ToArray();
    bool androidXr = Path.GetFileName(path) == "AndroidXrBuild.cs";
    if (markers.Length != (androidXr ? 1 : 0) || markers.Any(m => m.Ancestors().OfType<IfStatementSyntax>().Any()))
        throw new InvalidOperationException("Unexpected Android XR profile marker in " + path);
}

Check("Android XR", "canOpen", "UNITY_ANDROID", xr);
Check("Phone, Quest and Pico", "canOpen", "UNITY_ANDROID");
Check("macOS", "PickMacTrack", "UNITY_STANDALONE_OSX");
Check("Other desktop", null, "UNITY_STANDALONE_WIN");
Check("Phone iOS", null, "UNITY_IOS");
Check("Editor", "OpenFilePanel", "UNITY_EDITOR", "UNITY_ANDROID");
Check("Development Android XR", "canOpen", "UNITY_ANDROID", "DEVELOPMENT_BUILD", xr);
Check("Development desktop", null, "UNITY_STANDALONE_LINUX", "DEVELOPMENT_BUILD");

static void Check(string profile, string picker, params string[] symbols)
{
    var roots = Directory.GetFiles(project + "/Runtime/App", "*.cs", SearchOption.AllDirectories)
        .Select(path => Parse(path, symbols)).ToList();
    var tokens = roots.SelectMany(r => r.DescendantTokens()).Select(t => t.ValueText).ToHashSet();
    bool editor = symbols.Contains("UNITY_EDITOR");
    bool diagnostics = editor || symbols.Contains("DEVELOPMENT_BUILD");
    void Require(bool condition, string feature)
    {
        if (!condition) throw new InvalidOperationException($"{profile} failed check for {feature}");
    }

    foreach (string feature in new[] {
        "UiCaptureLaunch", "-uiCapture", "ui-capture.request", "-captureDir", "ScreenCapture",
        "CaptureDynamicPromoReel", "SessionCapture", "TrackingReport", "_handsLogTimer",
        "OnCameraFrame", "GetCommandLineArgs", "-captureLookUp", "-uiHandheld", "-uiSelfTest",
        "NearestDepth", "SetVirtualOverride"
    }) Require(tokens.Contains(feature) == diagnostics, feature);
    Require(tokens.Contains("getStringExtra") == (!editor && diagnostics && symbols.Contains("UNITY_ANDROID")), "Android capture intent");
    Require(tokens.Contains("android.permission.HAND_TRACKING") == symbols.Contains(xr), "hand tracking prompt");
    Require(!tokens.Contains("AndroidXrApplicationId"), "application ID independent XR detection");
    foreach (string implementation in new[] { "canOpen", "PickMacTrack", "OpenFilePanel" })
        Require(tokens.Contains(implementation) == (implementation == picker), implementation);
    var methods = roots.SelectMany(r => r.DescendantNodes().OfType<MethodDeclarationSyntax>()).ToList();
    foreach (string name in new[] { "UiSetFeel", "UiSetBackground", "PaletteName", "HasTrackPicker" })
        Require(methods.Any(m => m.Identifier.ValueText == name), name);
    foreach (string name in new[] { "FillSources", "Execute" })
    {
        var method = methods.Single(m => m.Identifier.ValueText == name);
        Require(method.DescendantNodes().OfType<IfStatementSyntax>().Any(branch =>
            branch.Condition.DescendantTokens().Any(t => t.ValueText == "CanOpenTrack")
            && branch.Statement.DescendantTokens().Any(t => t.ValueText == (name == "FillSources" ? "OpenTrack" : "OpenUserTrack"))),
            name + " guards file picking");
    }
    if (symbols.Contains(xr))
    {
        var request = methods.Single(m => m.Identifier.ValueText == "Boot")
            .DescendantNodes().OfType<IfStatementSyntax>()
            .Single(branch => branch.Statement.DescendantTokens().Any(t => t.ValueText == "RequestUserPermission"));
        Require(request.Condition.DescendantTokens().Any(t => t.ValueText == "Immersive"), "active immersive session");
    }
    Console.WriteLine($"{profile} player source checks passed");
}
