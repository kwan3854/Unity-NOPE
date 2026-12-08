// No csc.rsp: Unity 6 compiles this at its default -langversion:9.0. The C# 14 block is inside #if UNITY_7000_0_OR_NEWER,
// so on Unity 6 the compiler skips it without parsing it.
namespace LangProbe.Gates
{
#if UNITY_7000_0_OR_NEWER
    public static class IfExt { extension(int x) { public int Plus1 => x + 1; } }
    public static class U7IfBlock { public static string Run() => 41.Plus1 == 42 ? "C# 14 branch compiled+ran" : "FAIL"; }
#else
    public static class U7IfBlock { public static string Run() { return "pre-7 branch (C# 14 branch skipped)"; } }
#endif
}
