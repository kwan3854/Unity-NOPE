// lang=12 | ref readonly parameters
namespace LangProbe.c12_ref_readonly_parameters
{
    public static class Probe
    {
        static int Read(ref readonly int x) => x + 1;
        public static string Run() { int v = 41; return Read(ref v) == 42 && Read(in v) == 42 ? "ok" : "FAIL"; }
    }
}
