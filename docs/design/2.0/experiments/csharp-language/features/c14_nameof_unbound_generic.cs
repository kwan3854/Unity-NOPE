// lang=14 | nameof on unbound generic types
using System.Collections.Generic;
namespace LangProbe.c14_nameof_unbound_generic
{
    public static class Probe { public static string Run() => nameof(List<>) == "List" && nameof(Dictionary<,>) == "Dictionary" ? "ok" : "FAIL"; }
}
