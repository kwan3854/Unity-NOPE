// Negative Probe G4 (C# 14): Symmetric dual-extension architecture — BOTH UniTask and Awaitable
// provide `OfSym` via C# 14 `extension(Result)` blocks. When both namespaces are imported,
// an untyped `async () => 42` lambda gives explicit CS0121 (ambiguous) instead of silently picking one!
#nullable enable
using System;
using System.Threading.Tasks;
using NopeExt;
using NopeExt.Awaitables;

namespace Probes.SymUniTask
{
    public static class UniExt
    {
        extension(NopeExt.Result)
        {
            public static FakeUniTask<NopeExt.Result<T, string>> OfSym<T>(Func<FakeUniTask<T>> f) =>
                new FakeUniTask<NopeExt.Result<T, string>>(NopeExt.Result<T, string>.Success(f().Value));
        }
    }
}

namespace Probes.SymAwaitable
{
    public static class AwExt
    {
        extension(NopeExt.Result)
        {
            public static FakeAwaitable<NopeExt.Result<T, string>> OfSym<T>(Func<FakeAwaitable<T>> f) =>
                new FakeAwaitable<NopeExt.Result<T, string>>(NopeExt.Result<T, string>.Success(f().Value));
        }
    }
}

namespace Probes.Neg
{
    using Probes.SymUniTask;
    using Probes.SymAwaitable;

    public static class DualExtSymmetricProbe
    {
        public static void M()
        {
            var r = NopeExt.Result.OfSym(async () =>
            {
                await Task.CompletedTask;
                return 42;
            });
            _ = r;
        }
    }
}
