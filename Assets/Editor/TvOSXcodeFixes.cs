#if UNITY_TVOS || UNITY_IOS
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// Cleans up the warnings Xcode shows for Unity's exported Apple TV project. Runs after every tvOS
// build (BuildTvOS.cs or the Build menu), because Unity rewrites the project each time.
//   1. Top Shelf images: Unity writes transparent placeholders; Xcode wants opaque ones. Replace
//      them with solid Palette.Shadow images (they compress to a few KB, no size cost).
//   2. IL2CPP compiles the game's C++ for tvOS 10.12, below libc++'s supported floor, so every file
//      prints "no longer supported by libc++". Silence that #warning in the generated code.
//   3. libtool "has no symbols": High stripping leaves some IL2CPP objects empty. Filter the line.
//   4. "Run Script will be run during every build": mark the IL2CPP phase as always-run (it is).
//   5. UnityFramework deprecation warnings come from Unity's own trampoline code: hide them there.
//   6. "Update to recommended settings": record the current Xcode as already checked, and keep the
//      newer defaults that break Unity's project off (User Script Sandboxing blocks the IL2CPP Run
//      Script; Module Verifier and quoted-include checks reject UnityFramework's headers).
//      Don't click "Update to recommended settings" in Xcode: it turns those back on.
public static class TvOSXcodeFixes
{
    [PostProcessBuild(100)]
    public static void OnPostprocessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.tvOS) return;
        FixTopShelf(path);
        FixProject(PBXProject.GetPBXProjectPath(path));
        Debug.Log("[TvOSXcodeFixes] patched the Xcode project at " + path);
    }

    static void FixTopShelf(string root)
    {
        var dir = Path.Combine(root, "Unity-iPhone/Images.xcassets/AppIcon.brandassets");
        if (!Directory.Exists(dir)) return;
        foreach (var png in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
        {
            if (!png.Contains("Top Shelf")) continue;
            var m = Regex.Match(Path.GetFileName(png), @"(\d+)x(\d+)");
            if (!m.Success) continue;
            int w = int.Parse(m.Groups[1].Value), h = int.Parse(m.Groups[2].Value);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color32[w * h];
            Color32 c = Palette.Shadow;
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels32(px);
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }

    static void FixProject(string pbxPath)
    {
        var proj = new PBXProject();
        proj.ReadFromFile(pbxPath);
        proj.AddBuildProperty(proj.GetUnityFrameworkTargetGuid(), "OTHER_CFLAGS", "-Wno-deprecated-declarations");
        // Marking the project as checked by a modern Xcode (below) turns on its default User Script
        // Sandboxing, which blocks the IL2CPP Run Script from reading/writing the project folder.
        // Unity's scripts need that access, so keep sandboxing off everywhere.
        // Xcode's "recommended settings" also add the Module Verifier and strict framework-header
        // checks, which Unity's generated UnityFramework headers fail ("could not build module 'Test'",
        // "double-quoted include in framework header"). Keep those off too.
        foreach (var guid in new[] { proj.ProjectGuid(), proj.GetUnityMainTargetGuid(), proj.GetUnityFrameworkTargetGuid(), proj.TargetGuidByName("GameAssembly") })
        {
            if (string.IsNullOrEmpty(guid)) continue;
            proj.SetBuildProperty(guid, "ENABLE_USER_SCRIPT_SANDBOXING", "NO");
            proj.SetBuildProperty(guid, "ENABLE_MODULE_VERIFIER", "NO");
            proj.SetBuildProperty(guid, "CLANG_WARN_QUOTED_INCLUDE_IN_FRAMEWORK_HEADER", "NO");
        }
        string s = proj.WriteToString();

        // IL2CPP: silence libc++'s #warning, and drop libtool's empty-object notices (keeping the exit code).
        const string argsEnd = "--configuration=\\\"$IL2CPP_CONFIG\\\"\\n    )";
        if (s.Contains(argsEnd) && !s.Contains("-Wno-#warnings"))
            s = s.Replace(argsEnd, "--configuration=\\\"$IL2CPP_CONFIG\\\"\\n    --compiler-flags=\\\"-Wno-#warnings\\\"\\n    )");
        const string run = "\\\"$IL2CPP\\\" \\\"${ARGS[@]}\\\"\\nif [ $? -ne 0 ]; then";
        if (s.Contains(run))
            s = s.Replace(run, "set -o pipefail\\n\\\"$IL2CPP\\\" \\\"${ARGS[@]}\\\" 2>&1 | { grep -v \\\"has no symbols\\\" || true; }\\nif [ $? -ne 0 ]; then");

        // The IL2CPP phase has no declared outputs: say it always runs.
        s = Regex.Replace(s, @"(isa = PBXShellScriptBuildPhase;\s*\n)(?![\s\S]{0,40}alwaysOutOfDate)", "$1\t\t\talwaysOutOfDate = 1;\n");

        // Mark the project as checked by this Xcode (e.g. Xcode 27.2 -> 2720).
        string xcode = XcodeVersion();
        if (xcode != null && !s.Contains("LastUpgradeCheck"))
            s = Regex.Replace(s, @"(\n(\t+)attributes = \{\n)", "$1$2\tLastUpgradeCheck = " + xcode + ";\n", RegexOptions.None, System.TimeSpan.FromSeconds(1));

        File.WriteAllText(pbxPath, s);
    }

    static string XcodeVersion()
    {
        try
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/xcodebuild", "-version")
            { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
            string o = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            var m = Regex.Match(o, @"Xcode (\d+)\.(\d+)(?:\.(\d+))?");
            if (!m.Success) return null;
            return m.Groups[1].Value + m.Groups[2].Value + (m.Groups[3].Success ? m.Groups[3].Value : "0");
        }
        catch { return null; }
    }
}
#endif
