#if METHOD_BUILDER_PROBE
// Does C# 10+ method-level [AsyncMethodBuilder(...)] allow an arity-2 return type Two<T, E>?
// Compile with -p:DefineConstants=METHOD_BUILDER_PROBE -p:LangVersion=14.0 to see the diagnostic.
using System;
using System.Runtime.CompilerServices;

public struct TwoM<T, E> { }

public struct TwoMBuilder<T, E>
{
    public static TwoMBuilder<T, E> Create() => default;
    public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => sm.MoveNext();
    public void SetStateMachine(IAsyncStateMachine sm) { }
    public void SetResult(T value) { }
    public void SetException(Exception e) { }
    public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine { }
    public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine { }
    public TwoM<T, E> Task => default;
}

public static class MethodBuilderProbe
{
    [AsyncMethodBuilder(typeof(TwoMBuilder<,>))]
    public static async TwoM<int, string> M()
    {
        await System.Threading.Tasks.Task.Yield();
        return 1;
    }
}
#endif
