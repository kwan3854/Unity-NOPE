#if ARITY_PROBE
// Does C# accept a task-like type with two type parameters (Result<T, E>) as an async return type?
// Compile with -p:DefineConstants=ARITY_PROBE to see the diagnostic.
using System;
using System.Runtime.CompilerServices;

[AsyncMethodBuilder(typeof(Two<,>.Builder))]
public struct Two<T, E>
{
    public struct Builder
    {
        public static Builder Create() => default;
        public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => sm.MoveNext();
        public void SetStateMachine(IAsyncStateMachine sm) { }
        public void SetResult(T value) { }
        public void SetException(Exception e) { }
        public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine { }
        public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine { }
        public Two<T, E> Task => default;
    }
}

public static class ArityProbe
{
    public static async Two<int, string> M() { await System.Threading.Tasks.Task.Yield(); return 1; }
}
#endif
