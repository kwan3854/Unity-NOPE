#if CFE_VALUETASK_AMBIGUITY_PROBE
// Negative compile probe: on CFE 3.7.0's net6.0+ / net8.0 assets, importing
// CSharpFunctionalExtensions.ValueTasks alongside CSharpFunctionalExtensions triggers CS0121
// for untyped async lambdas on synchronous receivers (Map, Bind, Tap, Ensure, Maybe.Map),
// while Task<Result<...>> receivers remain unambiguous.
// Run: dotnet build -c Release -p:DefineConstants=CFE_VALUETASK_AMBIGUITY_PROBE
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using CSharpFunctionalExtensions.ValueTasks;

public static class CfeValueTaskAmbiguityProbe
{
    public static void SyncReceivers(Result<int, string> r, Maybe<int> m)
    {
        _ = r.Map(async x => await Task.FromResult(x + 1));
        _ = r.Bind(async x => Result.Success<int, string>(await Task.FromResult(x + 1)));
        _ = r.Tap(async x => await Task.CompletedTask);
        _ = r.Ensure(async x => await Task.FromResult(x > 0), "bad");
        _ = m.Map(async x => await Task.FromResult(x + 1));
    }

    public static Task<Result<int, string>> TaskReceiver(Task<Result<int, string>> tr) =>
        tr.Map(async x => await Task.FromResult(x + 1)); // unambiguous: receiver is Task<Result<...>>
}
#elif CFE_VALUETASK_CONTROL_PROBE
// Positive control: the exact same 6 calls without `using CSharpFunctionalExtensions.ValueTasks;`
// Run: dotnet build -c Release -p:DefineConstants=CFE_VALUETASK_CONTROL_PROBE
using System.Threading.Tasks;
using CSharpFunctionalExtensions;

public static class CfeValueTaskAmbiguityProbe
{
    public static void SyncReceivers(Result<int, string> r, Maybe<int> m)
    {
        _ = r.Map(async x => await Task.FromResult(x + 1));
        _ = r.Bind(async x => Result.Success<int, string>(await Task.FromResult(x + 1)));
        _ = r.Tap(async x => await Task.CompletedTask);
        _ = r.Ensure(async x => await Task.FromResult(x > 0), "bad");
        _ = m.Map(async x => await Task.FromResult(x + 1));
    }

    public static Task<Result<int, string>> TaskReceiver(Task<Result<int, string>> tr) =>
        tr.Map(async x => await Task.FromResult(x + 1));
}
#endif
