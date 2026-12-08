// lang=14 | null-conditional assignment a?.B = v
namespace LangProbe.c14_null_conditional_assignment
{
    public sealed class Node { public int V; }
    public static class Probe { public static string Run() { Node n = new Node(); Node m = null; n?.V = 3; m?.V = 4; return n.V == 3 ? "ok" : "FAIL"; } }
}
