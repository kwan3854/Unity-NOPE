// Assembly 1 (NOPE core): defines Result<T, E> and static class Result with UniTask-style Result.Of(...)
// without knowing anything about Awaitable!
#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace NopeExt
{
    public struct FakeUniTaskBuilder<T>
    {
        private T _v;
        public static FakeUniTaskBuilder<T> Create() => default;
        public void Start<TSM>(ref TSM sm) where TSM : IAsyncStateMachine => sm.MoveNext();
        public void SetStateMachine(IAsyncStateMachine sm) { }
        public void SetResult(T v) => _v = v;
        public void SetException(Exception e) => throw e;
        public void AwaitOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : INotifyCompletion where TSM : IAsyncStateMachine { }
        public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA a, ref TSM sm) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine { }
        public FakeUniTask<T> Task => new FakeUniTask<T>(_v);
    }

    [AsyncMethodBuilder(typeof(FakeUniTaskBuilder<>))]
    public readonly struct FakeUniTask<T>
    {
        private readonly T _value;
        public FakeUniTask(T value) => _value = value;
        public T Value => _value;
        public Task<T> AsTask() => Task.FromResult(_value);
    }

    public readonly struct Result<T, E>
    {
        public readonly bool IsSuccess;
        public readonly T Value;
        public readonly E Error;

        private Result(bool ok, T value, E error) { IsSuccess = ok; Value = value; Error = error; }
        public static Result<T, E> Success(T value) => new Result<T, E>(true, value, default!);
        public static Result<T, E> Failure(E error) => new Result<T, E>(false, default!, error);
        public override string ToString() => IsSuccess ? $"Success({Value})" : $"Failure({Error})";
    }

    // Matches NOPE's actual non-generic `public readonly partial struct Result`
    public readonly struct Result
    {
        public static Result<T, E> Success<T, E>(T value) => Result<T, E>.Success(value);
        public static Result<T, E> Failure<T, E>(E error) => Result<T, E>.Failure(error);

        // Core (or UniTask) factory overload on `Result` directly
        public static FakeUniTask<Result<T, string>> Of<T>(Func<FakeUniTask<T>> factory)
        {
            var ut = factory();
            return new FakeUniTask<Result<T, string>>(Result<T, string>.Success(ut.Value));
        }
    }

    // Separate static class to probe whether C# 14 allows `extension(StaticClass)`
    public static class StaticResultHelper { }
}
