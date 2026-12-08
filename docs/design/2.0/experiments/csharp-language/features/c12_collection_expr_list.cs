// lang=12 | collection expressions: List<T>, IEnumerable<T>, IReadOnlyList<T>
using System.Collections.Generic;
using System.Linq;
namespace LangProbe.c12_collection_expr_list
{
    public static class Probe
    {
        public static string Run()
        {
            List<int> l = [1, 2, 3];
            IEnumerable<int> e = [1, 2];
            IReadOnlyList<int> r = [.. l, 4];
            return l.Count == 3 && e.Sum() == 3 && r.Count == 4 ? "ok" : "FAIL";
        }
    }
}
