// lang=11 | ref fields in ref structs (runtime feature ByRefFields)
namespace LangProbe.c11_ref_fields
{
    public ref struct RefBox { public ref int Target; public RefBox(ref int t) { Target = ref t; } }
    public static class Probe
    {
        public static string Run() { int x = 1; var b = new RefBox(ref x); b.Target = 42; return x == 42 ? "ok" : "FAIL"; }
    }
}
