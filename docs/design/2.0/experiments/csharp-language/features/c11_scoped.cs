// lang=11 | scoped parameters and locals (no ref fields)
using System;
namespace LangProbe.c11_scoped
{
    public static class Probe
    {
        static int Sum(scoped ReadOnlySpan<int> s) { int t = 0; foreach (var v in s) t += v; return t; }
        public static string Run() { scoped Span<int> buf = stackalloc int[3] { 1, 2, 3 }; return Sum(buf) == 6 ? "ok" : "FAIL"; }
    }
}
