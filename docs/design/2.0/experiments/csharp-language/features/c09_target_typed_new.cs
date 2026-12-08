// lang=9 | target-typed new()
using System.Collections.Generic;
namespace LangProbe.c09_target_typed_new
{
    public static class Probe
    {
        public static string Run() { List<int> l = new() { 1, 2 }; Dictionary<string, int> d = new(); d["a"] = 1; return l.Count + d.Count == 3 ? "ok" : "FAIL"; }
    }
}
