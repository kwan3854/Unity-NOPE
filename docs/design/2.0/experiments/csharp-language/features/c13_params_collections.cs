// lang=13 | params IEnumerable<T>, params List<T>, params IReadOnlyList<T>
using System.Collections.Generic;
using System.Linq;
namespace LangProbe.c13_params_collections
{
    public static class Probe
    {
        static int A(params IEnumerable<int> xs) => xs.Sum();
        static int B(params List<int> xs) => xs.Count;
        static int C(params IReadOnlyList<int> xs) => xs.Count;
        public static string Run() => A(1, 2) == 3 && B(1, 2, 3) == 3 && C() == 0 ? "ok" : "FAIL";
    }
}
