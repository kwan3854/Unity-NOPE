// lang=11 | list patterns with slice pattern on arrays and lists
using System.Collections.Generic;
namespace LangProbe.c11_list_patterns
{
    public static class Probe
    {
        public static string Run()
        {
            int[] a = { 1, 2, 3, 4 };
            var l = new List<int> { 1, 2 };
            bool ok = a is [1, .. var mid, 4] && mid.Length == 2 && l is [1, _] && a is not [];
            return ok ? "ok" : "FAIL";
        }
    }
}
