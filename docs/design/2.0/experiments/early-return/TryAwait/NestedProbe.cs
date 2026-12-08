#if NESTED_PROBE
// Is a nested generic type with one own type parameter (Outer<E>.Of<T>) accepted as a task-like type?
using System;
using System.Runtime.CompilerServices;

public static class Outer<E>
{
    [AsyncMethodBuilder(typeof(Outer<>.Builder<>))]
    public struct Of<T> { }

    public struct Builder<T>
    {
        public static Builder<T> Create() => default;
        public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => sm.MoveNext();
        public void SetStateMachine(IAsyncStateMachine sm) { }
        public void SetResult(T value) { }
        public void SetException(Exception e) { }
        public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine { }
        public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine { }
        public Of<T> Task => default;
    }
}

public static class NestedProbe
{
    public static async Outer<string>.Of<int> M() { await System.Threading.Tasks.Task.Yield(); return 1; }
}
#endif
