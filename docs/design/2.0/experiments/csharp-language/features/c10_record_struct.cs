// lang=10 | record struct and readonly record struct
namespace LangProbe.c10_record_struct
{
    public record struct P(int X, int Y);
    public readonly record struct Q(int X);
    public static class Probe
    {
        public static string Run() { var p = new P(1, 2); var p2 = p with { Y = 3 }; return p != p2 && p2.Y == 3 && new Q(1) == new Q(1) ? "ok" : "FAIL"; }
    }
}
