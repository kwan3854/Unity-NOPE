// Compile-only stand-in for UnityEngine.Awaitable (Unity 2023.1+ / 6000.x).
// Only the shape NOPE needs: task-like Awaitable / Awaitable<T> with async method builders.
// Continuations are backed by System.Threading.Tasks so code that awaits it does not hang,
// but none of Unity's semantics (pooling, single await, PlayerLoop scheduling) are modelled.
// Constructors are internal, as in Unity, so code built against the stub cannot create or subclass them.
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
namespace UnityEngine
{
    [AsyncMethodBuilder(typeof(AwaitableAsyncMethodBuilder))]
    public class Awaitable
    {
        internal Awaitable() { }
        internal Task Task;
        public Awaiter GetAwaiter() => new Awaiter(Task.GetAwaiter());
        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly TaskAwaiter _a;
            internal Awaiter(TaskAwaiter a) { _a = a; }
            public bool IsCompleted => _a.IsCompleted;
            public void GetResult() => _a.GetResult();
            public void OnCompleted(Action c) => _a.OnCompleted(c);
        }
        public struct AwaitableAsyncMethodBuilder
        {
            private AsyncTaskMethodBuilder _b;
            public static AwaitableAsyncMethodBuilder Create() => new AwaitableAsyncMethodBuilder { _b = AsyncTaskMethodBuilder.Create() };
            public Awaitable Task => new Awaitable { Task = _b.Task };
            public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => _b.Start(ref sm);
            public void SetStateMachine(IAsyncStateMachine sm) => _b.SetStateMachine(sm);
            public void SetResult() => _b.SetResult();
            public void SetException(Exception e) => _b.SetException(e);
            public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine => _b.AwaitOnCompleted(ref a, ref sm);
            public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine => _b.AwaitUnsafeOnCompleted(ref a, ref sm);
        }
        public struct AwaitableAsyncMethodBuilder<T>
        {
            private AsyncTaskMethodBuilder<T> _b;
            public static AwaitableAsyncMethodBuilder<T> Create() => new AwaitableAsyncMethodBuilder<T> { _b = AsyncTaskMethodBuilder<T>.Create() };
            public Awaitable<T> Task => new Awaitable<T> { Task = _b.Task };
            public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => _b.Start(ref sm);
            public void SetStateMachine(IAsyncStateMachine sm) => _b.SetStateMachine(sm);
            public void SetResult(T r) => _b.SetResult(r);
            public void SetException(Exception e) => _b.SetException(e);
            public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine => _b.AwaitOnCompleted(ref a, ref sm);
            public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine => _b.AwaitUnsafeOnCompleted(ref a, ref sm);
        }
    }
    [AsyncMethodBuilder(typeof(Awaitable.AwaitableAsyncMethodBuilder<>))]
    public class Awaitable<T>
    {
        internal Awaitable() { }
        internal Task<T> Task;
        public Awaiter GetAwaiter() => new Awaiter(Task.GetAwaiter());
        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly TaskAwaiter<T> _a;
            internal Awaiter(TaskAwaiter<T> a) { _a = a; }
            public bool IsCompleted => _a.IsCompleted;
            public T GetResult() => _a.GetResult();
            public void OnCompleted(Action c) => _a.OnCompleted(c);
        }
    }
}
