// lang=14 | extension blocks: instance extension methods, generic receiver
using System.Collections.Generic;
namespace LangProbe.c14_extension_methods_block
{
    public static class Ext
    {
        extension(string s) { public string Twice() => s + s; }
        extension<T>(List<T> list) { public T FirstOr(T fallback) => list.Count > 0 ? list[0] : fallback; }
    }
    public static class Probe { public static string Run() => "ab".Twice() == "abab" && new List<int>().FirstOr(7) == 7 ? "ok" : "FAIL"; }
}
