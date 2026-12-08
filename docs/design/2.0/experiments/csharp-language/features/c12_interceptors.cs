// lang=12 | csc-only | interceptors, path form [InterceptsLocation(path, line, column)], interceptor in namespace LangProbe.Intercept
// The path is relative to this file, the call site is line 12 column 70 (1-based, the token "Original") of this file. Do not move it.
using System.Runtime.CompilerServices;
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class InterceptsLocationAttribute : System.Attribute { public InterceptsLocationAttribute(string filePath, int line, int column) { } }
}
namespace LangProbe.c12_interceptors
{
    public static class Target { public static string Original() => "original"; }
    public static class Probe { public static string Run() => Target.Original() == "intercepted" ? "ok" : "FAIL call was not intercepted"; }
}
namespace LangProbe.Intercept
{
    internal static class Interceptors
    {
        [InterceptsLocation("c12_interceptors.cs", 12, 70)]
        internal static string Replacement() => "intercepted";
    }
}
