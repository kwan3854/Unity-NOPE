// lang=13 | implicit index (^) in object initializers
namespace LangProbe.c13_implicit_index_in_initializer
{
    public sealed class Holder { public int[] Slots = new int[4]; }
    public static class Probe { public static string Run() { var h = new Holder { Slots = { [^1] = 9 } }; return h.Slots[3] == 9 ? "ok" : "FAIL"; } }
}
