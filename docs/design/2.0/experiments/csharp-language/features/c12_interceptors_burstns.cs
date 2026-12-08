// lang=12 | interceptors, path form, interceptor declared in namespace Unity.Burst.Interceptors (Unity 7 already lists it)
// The path is relative to this file, the call site is line 12 column 70 (1-based, the token "Original") of this file. Do not move it.
using System.Runtime.CompilerServices;
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class InterceptsLocationAttribute : System.Attribute { public InterceptsLocationAttribute(string filePath, int line, int column) { } }
}
namespace LangProbe.c12_interceptors_burstns
{
    public static class Target { public static string Original() => "original"; }
    public static class Probe { public static string Run() => Target.Original() == "intercepted" ? "ok" : "FAIL call was not intercepted"; }
}
namespace Unity.Burst.Interceptors
{
    internal static class LangProbeInterceptors
    {
        [InterceptsLocation("c12_interceptors_burstns.cs", 12, 70)]
        internal static string Replacement() => "intercepted";
    }
}
