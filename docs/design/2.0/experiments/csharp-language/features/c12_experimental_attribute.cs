// lang=12 | [Experimental] (attribute polyfilled before .NET 8); use without the pragma is error LANGPROBE001
using System.Diagnostics.CodeAnalysis;
namespace LangProbe.c12_experimental_attribute
{
    public static class Api { [Experimental("LANGPROBE001")] public static int New() => 42; }
    public static class Probe
    {
#pragma warning disable LANGPROBE001
        public static string Run() => Api.New() == 42 ? "ok" : "FAIL";
#pragma warning restore LANGPROBE001
    }
}
