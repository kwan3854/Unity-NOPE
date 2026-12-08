// lang=14 | extension operators declared in an extension block
namespace LangProbe.c14_extension_operators
{
    public readonly struct V { public readonly int X; public V(int x) { X = x; } }
    public static class Ext { extension(V) { public static V operator +(V a, V b) => new V(a.X + b.X); } }
    public static class Probe { public static string Run() => (new V(1) + new V(2)).X == 3 ? "ok" : "FAIL"; }
}
