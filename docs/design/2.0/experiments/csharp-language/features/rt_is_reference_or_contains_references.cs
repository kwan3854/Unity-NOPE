// lang=7.3 | runtime | RuntimeHelpers.IsReferenceOrContainsReferences<T>()
using System.Runtime.CompilerServices;
namespace LangProbe.rt_is_reference_or_contains_references
{
    public struct WithRef { public string S; }
    public struct NoRef { public int I; }
    public static class Probe
    {
        public static string Run() => RuntimeHelpers.IsReferenceOrContainsReferences<WithRef>() && !RuntimeHelpers.IsReferenceOrContainsReferences<NoRef>() && RuntimeHelpers.IsReferenceOrContainsReferences<string>() ? "ok" : "FAIL";
    }
}
