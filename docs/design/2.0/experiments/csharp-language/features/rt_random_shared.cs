// lang=7.3 | runtime | Random.Shared (.NET 6+ API)
using System;
namespace LangProbe.rt_random_shared
{
    public static class Probe { public static string Run() { int v = Random.Shared.Next(10); return v >= 0 && v < 10 ? "ok" : "FAIL"; } }
}
