// lang=15 | preview | dictionary expressions [k: v]
using System.Collections.Generic;
namespace LangProbe.c15_dictionary_expressions
{
    public static class Probe { public static string Run() { Dictionary<string, int> d = ["a": 1, "b": 2]; return d["b"] == 2 ? "ok" : "FAIL"; } }
}
