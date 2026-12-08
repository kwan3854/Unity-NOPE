// Negative Probe G3 (C# 14): When BOTH `using NopeExt;` (core/UniTask Result.Of) and
// `using NopeExt.Awaitables;` (static extension Result.Of) are imported, what happens to an
// untyped `async () => 42` lambda passed to `Result.Of(...)`?
// Note: Does core member Result.Of(Func<FakeUniTask<T>>) shadow the static extension Result.Of(Func<FakeAwaitable<T>>),
// or is it CS0121 ambiguous?! Let's observe the EXACT compiler behavior!
#nullable enable
using System.Threading.Tasks;
using NopeExt;
using NopeExt.Awaitables;

namespace Probes.Neg
{
    public static class DualBackendLambdaProbe
    {
        public static void M()
        {
            // Untyped async lambda: converts to BOTH Func<FakeUniTask<int>> AND Func<FakeAwaitable<int>>
            var r = NopeExt.Result.Of(async () =>
            {
                await Task.CompletedTask;
                return 42;
            });
            // Force check of which return type (if any) was inferred!
            FakeAwaitable<NopeExt.Result<int, string>> mustBeAwaitable = r;
            _ = mustBeAwaitable;
        }
    }
}
