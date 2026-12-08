// lang=13 | partial properties and indexers
namespace LangProbe.c13_partial_properties
{
    public partial class P { public partial int X { get; set; } }
    public partial class P { private int _x; public partial int X { get => _x; set => _x = value * 2; } }
    public static class Probe { public static string Run() { var p = new P(); p.X = 21; return p.X == 42 ? "ok" : "FAIL"; } }
}
