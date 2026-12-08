// lang=12 | primary constructors on classes and structs
namespace LangProbe.c12_primary_constructors
{
    public class Greeter(string name) { public string Greet() => "hi " + name; }
    public readonly struct Pair(int a, int b) { public int Sum => a + b; }
    public static class Probe
    {
        public static string Run() => new Greeter("x").Greet() == "hi x" && new Pair(1, 2).Sum == 3 ? "ok" : "FAIL";
    }
}
