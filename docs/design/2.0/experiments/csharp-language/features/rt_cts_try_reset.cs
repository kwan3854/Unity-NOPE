// lang=7.3 | runtime | CancellationTokenSource.TryReset (.NET 6+ API)
using System.Threading;
namespace LangProbe.rt_cts_try_reset
{
    public static class Probe { public static string Run() { using (var cts = new CancellationTokenSource()) { return cts.TryReset() ? "ok" : "FAIL"; } } }
}
