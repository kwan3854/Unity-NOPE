// lang=12 | using alias for any type (tuples, arrays)
using Point2 = (int X, int Y);
using Ints = int[];
namespace LangProbe.c12_alias_any_type
{
    public static class Probe
    {
        public static string Run() { Point2 p = (1, 2); Ints a = new[] { p.X, p.Y }; return a.Length == 2 && p.Y == 2 ? "ok" : "FAIL"; }
    }
}
