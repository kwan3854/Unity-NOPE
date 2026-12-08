// lang=8 | runtime | IAsyncEnumerable (await foreach, async iterator) and IAsyncDisposable (await using)
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace LangProbe.rt_async_streams_disposable
{
    public sealed class Res : IAsyncDisposable { public bool Disposed; public ValueTask DisposeAsync() { Disposed = true; return default; } }
    public static class Probe
    {
        static async IAsyncEnumerable<int> Gen() { for (int i = 1; i <= 3; i++) { await Task.CompletedTask; yield return i; } }
        static async Task<(int, bool)> Use() { int s = 0; var r = new Res(); await using (r) { await foreach (var v in Gen()) s += v; } return (s, r.Disposed); }
        public static string Run() { var t = Use(); return t.IsCompleted && t.Result.Item1 == 6 && t.Result.Item2 ? "ok" : "FAIL"; }
    }
}
