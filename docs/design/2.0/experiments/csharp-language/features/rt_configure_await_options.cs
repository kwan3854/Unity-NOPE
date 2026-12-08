// lang=7.3 | runtime | Task.ConfigureAwait(ConfigureAwaitOptions) (.NET 8+ API)
using System;
using System.Threading.Tasks;
namespace LangProbe.rt_configure_await_options
{
    public static class Probe
    {
        static async Task<bool> Swallow() { await Task.FromException(new InvalidOperationException()).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); return true; }
        public static string Run() { var t = Swallow(); return t.IsCompleted && t.Result ? "ok" : "FAIL"; }
    }
}
