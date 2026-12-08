// C# 14 syntax in an assembly gated by a versionDefines entry on the Unity version (>= 7000.0.0a1).
namespace LangProbe.Gates
{
    public static class VdExt { extension(int x) { public int Twice => x * 2; } }
    public static class U7VersionDefine { public static string Run() => 21.Twice == 42 ? "compiled+ran (C# 14 extension property)" : "FAIL"; }
}
