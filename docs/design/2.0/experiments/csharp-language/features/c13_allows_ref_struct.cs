// lang=13 | allows ref struct anti-constraint (runtime feature ByRefLikeGenerics)
using System;
namespace LangProbe.c13_allows_ref_struct
{
    public static class Probe
    {
        static int Apply<T>(T v) where T : allows ref struct => 1;
        public static string Run() { ReadOnlySpan<int> s = stackalloc int[3]; return Apply(s) == 1 ? "ok" : "FAIL"; }
    }
}
