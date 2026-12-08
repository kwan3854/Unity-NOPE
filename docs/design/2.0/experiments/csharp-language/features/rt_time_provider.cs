// lang=7.3 | runtime | TimeProvider.System (.NET 8+ API)
using System;
namespace LangProbe.rt_time_provider
{
    public static class Probe { public static string Run() { var now = TimeProvider.System.GetUtcNow(); return Math.Abs((now - DateTimeOffset.UtcNow).TotalSeconds) < 5 ? "ok" : "FAIL"; } }
}
