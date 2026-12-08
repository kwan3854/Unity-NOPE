// lang=9 | init-only setters (needs IsExternalInit)
namespace LangProbe.c09_init_only
{
    public sealed class Point { public int X { get; init; } public int Y { get; init; } }
    public static class Probe
    {
        public static string Run() { var p = new Point { X = 1, Y = 2 }; return p.X + p.Y == 3 ? "ok" : "FAIL"; }
    }
}
