// lang=14 | user-defined instance compound assignment operators (operator +=)
namespace LangProbe.c14_user_defined_compound_assignment
{
    public sealed class Acc { public int Total; public void operator +=(int x) { Total += x; } }
    public static class Probe { public static string Run() { var a = new Acc(); a += 2; a += 3; return a.Total == 5 ? "ok" : "FAIL"; } }
}
