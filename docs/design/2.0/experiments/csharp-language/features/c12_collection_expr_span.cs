// lang=12 | collection expressions: Span<T> and ReadOnlySpan<T> (non-constant elements)
using System;
namespace LangProbe.c12_collection_expr_span
{
    public static class Probe
    {
        public static string Run()
        {
            int x = 2;
            Span<int> s = [1, x, 3];
            ReadOnlySpan<int> r = [x, x, x, x];
            ReadOnlySpan<byte> c = [1, 2, 3];
            return s[1] == 2 && r.Length == 4 && c[2] == 3 ? "ok" : "FAIL";
        }
    }
}
