// lang=9 | pattern combinators and relational patterns
namespace LangProbe.c09_patterns
{
    public static class Probe
    {
        static string Classify(int x) => x switch { < 0 => "neg", 0 => "zero", > 0 and < 10 => "small", _ => "big" };
        public static string Run() { object o = 5; return Classify(-1) == "neg" && Classify(5) == "small" && o is not null and int ? "ok" : "FAIL"; }
    }
}
