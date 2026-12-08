// lang=10 | extended property patterns and const interpolated strings
namespace LangProbe.c10_extended_property_patterns
{
    public sealed class Inner { public int V; }
    public sealed class Outer { public Inner In = new Inner { V = 3 }; }
    public static class Probe
    {
        const string A = "o"; const string B = $"{A}k";
        public static string Run() { var o = new Outer(); return o is { In.V: 3 } ? B : "FAIL"; }
    }
}
