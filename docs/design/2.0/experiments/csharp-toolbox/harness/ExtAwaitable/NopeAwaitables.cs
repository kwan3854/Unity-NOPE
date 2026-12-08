// Assembly 2 (SEPARATE assembly `NOPE.Awaitables`):
// Uses C# 14 extension members to add:
//   1. A STATIC extension method `Result.Of(Func<FakeAwaitable<T>>)` directly onto `NopeExt.Result`
//      — resolving NOPE issue #112's `AwaitableResult` separate-class split!
//   2. INSTANCE extension properties & methods (`result.IsOk`, `result.ValueOr(fallback)`) onto `Result<T, E>`!
#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NopeExt;

namespace NopeExt.Awaitables
{
    public struct FakeAwaitableBuilder<T>
    {
        private T _v;
        public static FakeAwaitableBuilder<T> Create() => default;
        public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => sm.MoveNext();
        public void SetStateMachine(IAsyncStateMachine sm) { }
        public void SetResult(T v) => _v = v;
        public void SetException(Exception e) => throw e;
        public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine { }
        public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine { }
        public FakeAwaitable<T> Task => new FakeAwaitable<T>(_v);
    }

    [AsyncMethodBuilder(typeof(FakeAwaitableBuilder<>))]
    public readonly struct FakeAwaitable<T>
    {
        private readonly T _value;
        public FakeAwaitable(T value) => _value = value;
        public T Value => _value;
        public Task<T> AsTask() => Task.FromResult(_value);
    }

    public static class ResultAwaitableExtensions
    {
        // C# 14 STATIC extension block on `static class Result` from a SEPARATE assembly!
        extension(Result)
        {
            public static FakeAwaitable<Result<T, string>> Of<T>(Func<FakeAwaitable<T>> factory)
            {
                var aw = factory();
                return new FakeAwaitable<Result<T, string>>(Result<T, string>.Success(aw.Value));
            }

            public static string BackendTag => "Awaitable-StaticExtProperty";
        }

        // C# 14 INSTANCE extension block on `Result<T, E>` (including extension property!)
        extension<T, E>(Result<T, E> result)
        {
            public bool IsOk => result.IsSuccess;
            public T ValueOr(T fallback) => result.IsSuccess ? result.Value : fallback;
        }

        // C# 14 STATIC extension block on a `static class` (`StaticResultHelper`) from a separate assembly!
        extension(StaticResultHelper)
        {
            public static string StaticClassExt() => "StaticClass-OK";
        }
    }
}
