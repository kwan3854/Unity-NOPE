#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// The asynchronous state overloads of Result (#105, #212): Map, Bind, Tap, Ensure and Match with a state, on a plain
    /// receiver with an asynchronous callback, and on a task receiver with a synchronous or an asynchronous callback. The
    /// drivers compare each with the synchronous state overload (#81) for every state of the receiver and of the callback
    /// (A1 to A6, X7). The callback is the state, and a static lambda reaches it through its last argument: an overload
    /// that does not pass the state, or passes default, calls null and fails every case. Each call also pins its binding:
    /// a lambda that returns a task binds the asynchronous overload, as the delegate types of the driver require.
    /// </summary>
    public sealed class ResultAsyncStatePassingTests
    {
        private static readonly Result<int, string>[] Receivers =
        {
            Result<int, string>.Success(3),
            Result<int, string>.Success(0),
            Result<int, string>.Failure("e1"),
            default,
        };

        private static Result<int, string> Binder(int x) =>
            x > 0 ? Result<int, string>.Success(x * 2 + 1) : Result<int, string>.Failure("bound " + x);

#if NOPE_UNITASK
        [Test]
        public void MapState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map with a state", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f, static (x, g) => g(x)),
                (r, f) => r.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        [Test]
        public void BindState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.Bind with a state", Receivers, Binder,
                (r, f) => r.Bind(f, static (x, g) => g(x)),
                (r, f) => r.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => g(x)));
        }

        [Test]
        public void TapState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.Tap with a state", Receivers,
                (r, a) => r.Tap(a, static (x, g) => g(x)),
                (r, a) => r.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) => g(x)));
        }

        [Test]
        public void EnsureState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, bool, Result<int, string>>(
                "Result.Ensure with a state", Receivers, x => x > 0,
                (r, p) => r.Ensure(p, static (x, g) => g(x), "ensured"),
                (r, p) => r.Ensure(p, static (x, g) => g(x), "ensured"),
                (t, p) => t.Ensure(p, static (x, g) => g(x), "ensured"),
                (t, p) => t.Ensure(p, static (x, g) => g(x), "ensured"));
        }

        /// <summary>
        /// Match has a state overload with two synchronous callbacks and one with two asynchronous callbacks; none mixes
        /// them (#105). The mixed shapes of the driver therefore call the asynchronous one with the synchronous callback
        /// wrapped in a completed task, inside the lambda, so that what it throws is thrown where the library calls it.
        /// </summary>
        [Test]
        public void MatchState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Binary<Result<int, string>, int, string, int>(
                "Result.Match with a state", Receivers, x => x * 10, e => -1,
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => UniTask.FromResult(s.g(e))),
                (r, f, g) => r.Match((f, g), static (x, s) => UniTask.FromResult(s.f(x)), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => UniTask.FromResult(s.g(e))),
                (t, f, g) => t.Match((f, g), static (x, s) => UniTask.FromResult(s.f(x)), static (e, s) => s.g(e)));
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void MapState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map with a state", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f, static (x, g) => g(x)),
                (r, f) => r.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        [Test]
        public void BindState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                "Result.Bind with a state", Receivers, Binder,
                (r, f) => r.Bind(f, static (x, g) => g(x)),
                (r, f) => r.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => g(x)));
        }

        [Test]
        public void TapState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                "Result.Tap with a state", Receivers,
                (r, a) => r.Tap(a, static (x, g) => g(x)),
                (r, a) => r.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) => g(x)));
        }

        [Test]
        public void EnsureState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, bool, Result<int, string>>(
                "Result.Ensure with a state", Receivers, x => x > 0,
                (r, p) => r.Ensure(p, static (x, g) => g(x), "ensured"),
                (r, p) => r.Ensure(p, static (x, g) => g(x), "ensured"),
                (t, p) => t.Ensure(p, static (x, g) => g(x), "ensured"),
                (t, p) => t.Ensure(p, static (x, g) => g(x), "ensured"));
        }

        /// <summary>
        /// Match has a state overload with two synchronous callbacks and one with two asynchronous callbacks; none mixes
        /// them (#105). The mixed shapes of the driver therefore call the asynchronous one with the synchronous callback
        /// wrapped in a completed task, inside the lambda, so that what it throws is thrown where the library calls it.
        /// </summary>
        [Test]
        public void MatchState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Binary<Result<int, string>, int, string, int>(
                "Result.Match with a state", Receivers, x => x * 10, e => -1,
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (r, f, g) => r.Match((f, g), static (x, s) => s.f(x), static (e, s) => ManualAwaitable<int>.Completed(s.g(e))),
                (r, f, g) => r.Match((f, g), static (x, s) => ManualAwaitable<int>.Completed(s.f(x)), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => s.g(e)),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static (e, s) => ManualAwaitable<int>.Completed(s.g(e))),
                (t, f, g) => t.Match((f, g), static (x, s) => ManualAwaitable<int>.Completed(s.f(x)), static (e, s) => s.g(e)));
        }
#endif
    }
}
