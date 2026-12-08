// lang=15 | preview | collection expression arguments [with(capacity: n), ...]
using System.Collections.Generic;
namespace LangProbe.c15_collection_expr_arguments
{
    public static class Probe { public static string Run() { List<int> l = [with(capacity: 32), 1, 2]; return l.Capacity >= 32 && l.Count == 2 ? "ok" : "FAIL"; } }
}
