// lang=12 | expect=error | calling an [Experimental] API without suppressing its id must be a compile error
using System.Diagnostics.CodeAnalysis;
namespace LangProbe.x12_experimental_unsuppressed
{
    public static class Api { [Experimental("LANGPROBE002")] public static int New() => 42; }
    public static class Probe { public static string Run() => Api.New() == 42 ? "ok" : "FAIL"; }
}
