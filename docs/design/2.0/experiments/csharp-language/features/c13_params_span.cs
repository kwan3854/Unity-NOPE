// lang=13 | params ReadOnlySpan<T> and params Span<T>
using System;
namespace LangProbe.c13_params_span
{
    public static class Probe
    {
        static int Sum(params ReadOnlySpan<int> xs) { int s = 0; foreach (var x in xs) s += x; return s; }
        static int Count(params Span<string> xs) => xs.Length;
        public static string Run() => Sum(1, 2, 3) == 6 && Sum() == 0 && Count("a", "b") == 2 ? "ok" : "FAIL";
    }
}
