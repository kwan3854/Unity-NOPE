// lang=14 | first-class span conversions: array receiver for a ReadOnlySpan<T> extension method
using System;
namespace LangProbe.c14_first_class_span
{
    public static class Ext { public static int CountOf<T>(this ReadOnlySpan<T> s) => s.Length; }
    public static class Probe { public static string Run() { int[] a = { 1, 2, 3 }; return a.CountOf() == 3 ? "ok" : "FAIL"; } }
}
