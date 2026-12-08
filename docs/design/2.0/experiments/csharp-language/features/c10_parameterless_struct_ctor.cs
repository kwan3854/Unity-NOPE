// lang=10 | parameterless struct constructors and field initializers
namespace LangProbe.c10_parameterless_struct_ctor
{
    public struct S { public int X = 5; public int Y; public S() { Y = 7; } }
    public static class Probe
    {
        public static string Run() { var s = new S(); var d = default(S); return s.X == 5 && s.Y == 7 && d.X == 0 ? "ok" : "FAIL"; }
    }
}
