// lang=14 | field keyword in property accessors
namespace LangProbe.c14_field_keyword
{
    public sealed class C { public string Name { get => field ?? "none"; set => field = value?.Trim(); } }
    public static class Probe { public static string Run() { var c = new C(); var before = c.Name; c.Name = " x "; return before == "none" && c.Name == "x" ? "ok" : "FAIL"; } }
}
