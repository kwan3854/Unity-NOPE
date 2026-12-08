// C# 14 syntax in an assembly gated by defineConstraints UNITY_7000_0_OR_NEWER. Unity 6 must not compile (or parse) it.
namespace LangProbe.Gates
{
    public static class GateExt { extension(string s) { public string Shout => s.ToUpperInvariant() + "!"; } }
    public static class U7DefineConstraint { public static string Run() => "hi".Shout == "HI!" ? "compiled+ran (C# 14 extension property)" : "FAIL"; }
}
