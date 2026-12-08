// lang=12 | collection expressions: arrays and spread
namespace LangProbe.c12_collection_expr_array
{
    public static class Probe
    {
        public static string Run() { int[] a = [1, 2, 3]; int[] b = [0, .. a, 4]; int[] e = []; return b.Length == 5 && b[4] == 4 && e.Length == 0 ? "ok" : "FAIL"; }
    }
}
