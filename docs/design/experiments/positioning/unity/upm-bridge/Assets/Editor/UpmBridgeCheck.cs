// -executeMethod UpmBridgeCheck.Run -checkOut <file>
// Runs in the editor of a project whose only dependency is the bridge package. Reaching this method at all
// means that the package's dependency on CSharpFunctionalExtensions was resolved and that everything compiled.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using CfeUnityBridge;
using CSharpFunctionalExtensions;
using UnityEditor;
using UnityEngine;

public static class UpmBridgeCheck
{
    public static void Run()
    {
        string[] args = Environment.GetCommandLineArgs();
        string outPath = args[Array.IndexOf(args, "-checkOut") + 1];

        Assembly cfe = typeof(Result).Assembly;
        var tfm = cfe.GetCustomAttribute<TargetFrameworkAttribute>();
        string location = cfe.Location.Replace('\\', '/');
        int cache = location.IndexOf("Library/PackageCache/", StringComparison.Ordinal);
        if (cache >= 0) location = location.Substring(cache);

        var go = new GameObject("destroyed");
        UnityEngine.Object.DestroyImmediate(go);

        var sb = new StringBuilder();
        sb.AppendLine("- Unity " + Application.unityVersion + ", " + RuntimeInformation.FrameworkDescription);
        sb.AppendLine("- CFE assembly: " + cfe.GetName().Name + " " + cfe.GetName().Version + ", built for "
                      + (tfm != null ? tfm.FrameworkName : "unknown") + ", loaded from `" + location + "`");
        sb.AppendLine("- `ValueTask` overloads in that assembly: "
                      + (cfe.GetTypes().Any(t => t.Namespace == "CSharpFunctionalExtensions.ValueTasks") ? "yes" : "no"));
        sb.AppendLine("- `Result.Success<int, string>(41).Map(x => x + 1)` in project code: " + Result.Success<int, string>(41).Map(x => x + 1));
        sb.AppendLine("- Destroyed `GameObject`: CFE `Maybe<GameObject>.From(go).HasValue` is " + Maybe<GameObject>.From(go).HasValue
                      + "; the bridge package's `UnityMaybe.FromUnity(go).HasValue` is " + UnityMaybe.FromUnity(go).HasValue);
        File.WriteAllText(outPath, sb.ToString());
        EditorApplication.Exit(0);
    }
}
