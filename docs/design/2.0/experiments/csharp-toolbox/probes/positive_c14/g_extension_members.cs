// Probe G (C# 14 / Unity 7): Cross-assembly C# 14 extension members (`extension(Result)` static
// members + `extension<T, E>(Result<T, E>)` instance members) AND dual-backend coexistence
// (`using NopeExt;` + `using NopeExt.Awaitables;`).
#nullable enable
using System;
using NopeExt;
using NopeExt.Awaitables;

namespace Probes
{
    public static class P_G_ExtensionMembers
    {
        static FakeUniTask<int> FetchUniTask() => new FakeUniTask<int>(11);
        static FakeAwaitable<int> FetchAwaitable() => new FakeAwaitable<int>(22);

        public static string Run()
        {
            // 1. Call core Result.Of with UniTask delegate while BOTH namespaces are imported
            var rUni = NopeExt.Result.Of(() => new FakeUniTask<int>(10)).Value;
            var rUniMethodGroup = NopeExt.Result.Of(FetchUniTask).Value;

            // 2. Call SEPARATE-ASSEMBLY static extension Result.Of with Awaitable delegate!
            var rAw = NopeExt.Result.Of(() => new FakeAwaitable<int>(20)).Value;
            var rAwMethodGroup = NopeExt.Result.Of(FetchAwaitable).Value;

            // 3. Static extension property on Result from separate assembly!
            var tag = NopeExt.Result.BackendTag;

            // 4. Instance extension property & method on Result<T, E> from separate assembly!
            var ok = rAw.IsOk;
            var vOr = NopeExt.Result.Failure<int, string>("bad").ValueOr(99);

            // 5. Static extension method on a `static class` from a separate assembly!
            var sc = NopeExt.StaticResultHelper.StaticClassExt();

            return $"uni={rUni}/{rUniMethodGroup}; aw={rAw}/{rAwMethodGroup}; tag={tag}; IsOk={ok}; ValueOr={vOr}; staticClassExt={sc}";
        }
    }
}
