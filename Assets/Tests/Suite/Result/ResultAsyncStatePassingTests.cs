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
    /// OrElse, TapError and Check (#238) have the two shapes with an asynchronous callback only: the driver's shape with
    /// a task receiver and a synchronous callback calls the asynchronous overload with the synchronous callback wrapped
    /// in a completed task, inside the lambda, so that what it throws is thrown where the library calls it.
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

        private static Result<string, string> PositiveOrError(int x) =>
            x > 0 ? Result<string, string>.Success("checked " + x) : Result<string, string>.Failure("not positive: " + x);

        private static readonly Result<int, string>[] Fallbacks = { Result<int, string>.Success(9), Result<int, string>.Failure("fallback") };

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
        /// <summary>
        /// X1 (#58) holds for the state overload as for the one without a state: with UniTask, OrElse on a plain Result
        /// is not an async method, so a fallback that throws before it returns its task throws at the call.
        /// </summary>
        [Test]
        public void OrElseState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            foreach (var fallback in Fallbacks)
            {
                UniTaskEquivalence.Nullary<Result<int, string>, Result<int, string>, Result<int, string>>(
                    "Result.OrElse with a state, the fallback returns " + Describe.Value(fallback), Receivers, () => fallback,
                    (r, f) => r.OrElse(f, static g => g()),
                    (r, f) => r.OrElse(f, static g => g()),
                    (t, f) => t.OrElse(f, static g => UniTask.FromResult(g())),
                    (t, f) => t.OrElse(f, static g => g()),
                    Deviation.SynchronousThrow(58, "X1: OrElse(Result, state, Func<TState, UniTask<Result>>) is not an async method, as OrElse(Result, Func<UniTask<Result>>) is not; a fallback that throws before it returns its task throws synchronously"));
            }
        }

        /// <summary>
        /// What OrElse_UniTask_X1_AFallbackThatThrowsOrIsNull_ThrowsSynchronously_WithAValueReceiver_Issue58 (OrElseTests)
        /// pins for the overload without a state: on a plain Result the fallback's exception, or the null fallback's,
        /// is thrown at the call; on a UniTask of a Result it faults the returned task.
        /// </summary>
        [Test]
        public void OrElseState_UniTask_X1_AFallbackThatThrowsOrIsNull_DoesWhatOrElseWithoutAStateDoes_WithAValueReceiver_Issue238()
        {
            var boom = new System.InvalidOperationException("fallback");
            System.Func<string, UniTask<Result<int, string>>> throwing = s => throw boom;
            System.Func<string, UniTask<Result<int, string>>> missing = null;
            var failed = Result<int, string>.Failure("e1");
            var ok = Result<int, string>.Success(3);

            var thrown = Assert.Throws<System.InvalidOperationException>(() => failed.OrElse("state", throwing), "OrElse(Result, state, async fallback that throws)");
            Assert.That(thrown, Is.SameAs(boom));
            Assert.Throws<System.NullReferenceException>(() => failed.OrElse("state", missing), "OrElse(Result, state, null async fallback)");
            UniTaskRules.CompletesSynchronously("OrElse(Result success, state, async fallback that throws): not invoked", () => ok.OrElse("state", throwing), ok);
            UniTaskRules.CompletesSynchronously("OrElse(Result success, state, null async fallback): not invoked", () => ok.OrElse("state", missing), ok);

            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Result<int, string>>.Completed(failed).OrElse("state", throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom), "OrElse(UniTask<Result>, state, async fallback that throws): a faulted task");
            var nullFaulted = UniTaskProbe.Observe(() => ManualUniTask<Result<int, string>>.Completed(failed).OrElse("state", missing)).Outcome;
            Assert.That(nullFaulted.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(UniTask<Result>, state, null async fallback): a faulted task");
            Assert.That(nullFaulted.Exception, Is.TypeOf<System.NullReferenceException>());
        }

        [Test]
        public void TapErrorState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.UnaryAction<Result<int, string>, string, Result<int, string>>(
                "Result.TapError with a state", Receivers,
                (r, a) => r.TapError(a, static (e, g) => g(e)),
                (r, a) => r.TapError(a, static (e, g) => g(e)),
                (t, a) => t.TapError(a, static (e, g) =>
                {
                    g(e);
                    return UniTask.CompletedTask;
                }),
                (t, a) => t.TapError(a, static (e, g) => g(e)));
        }

        [Test]
        public void CheckState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, Result<string, string>, Result<int, string>>(
                "Result.Check with a state", Receivers, PositiveOrError,
                (r, f) => r.Check(f, static (x, g) => g(x)),
                (r, f) => r.Check(f, static (x, g) => g(x)),
                (t, f) => t.Check(f, static (x, g) => UniTask.FromResult(g(x))),
                (t, f) => t.Check(f, static (x, g) => g(x)));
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
        /// <summary>X1 (#58) does not apply: with Awaitable, OrElse on a plain Result is an async method, with or without a state.</summary>
        [Test]
        public void OrElseState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            foreach (var fallback in Fallbacks)
            {
                AwaitableEquivalence.Nullary<Result<int, string>, Result<int, string>, Result<int, string>>(
                    "Result.OrElse with a state, the fallback returns " + Describe.Value(fallback), Receivers, () => fallback,
                    (r, f) => r.OrElse(f, static g => g()),
                    (r, f) => r.OrElse(f, static g => g()),
                    (t, f) => t.OrElse(f, static g => ManualAwaitable<Result<int, string>>.Completed(g())),
                    (t, f) => t.OrElse(f, static g => g()));
            }
        }

        /// <summary>
        /// What OrElse_Awaitable_X1_AFallbackThatThrowsOrIsNull_FaultsTheReturnedTask_WithAValueReceiver_Issue58 (OrElseTests)
        /// pins for the overload without a state: the fallback's exception, or the null fallback's, faults the returned
        /// task, on a plain Result as on an Awaitable of one (rule A1, not X1).
        /// </summary>
        [Test]
        public void OrElseState_Awaitable_X1_AFallbackThatThrowsOrIsNull_DoesWhatOrElseWithoutAStateDoes_WithAValueReceiver_Issue238()
        {
            var boom = new System.InvalidOperationException("fallback");
            System.Func<string, UnityEngine.Awaitable<Result<int, string>>> throwing = s => throw boom;
            System.Func<string, UnityEngine.Awaitable<Result<int, string>>> missing = null;
            var failed = Result<int, string>.Failure("e1");
            var ok = Result<int, string>.Success(3);

            Expect.Equal(AwaitableProbe.Observe(() => failed.OrElse("state", throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom), "OrElse(Result, state, async fallback that throws): a faulted task (not X1)");
            var nullFaultedValue = AwaitableProbe.Observe(() => failed.OrElse("state", missing)).Outcome;
            Assert.That(nullFaultedValue.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(Result, state, null async fallback): a faulted task (not X1)");
            Assert.That(nullFaultedValue.Exception, Is.TypeOf<System.NullReferenceException>());
            AwaitableRules.CompletesSynchronously("OrElse(Result success, state, async fallback that throws): not invoked", () => ok.OrElse("state", throwing), ok);
            AwaitableRules.CompletesSynchronously("OrElse(Result success, state, null async fallback): not invoked", () => ok.OrElse("state", missing), ok);

            Expect.Equal(AwaitableProbe.Observe(() => AwaitableRules.Completed(failed).OrElse("state", throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom), "OrElse(Awaitable<Result>, state, async fallback that throws): a faulted task");
            var nullFaulted = AwaitableProbe.Observe(() => AwaitableRules.Completed(failed).OrElse("state", missing)).Outcome;
            Assert.That(nullFaulted.Kind, Is.EqualTo(OutcomeKind.Faulted), "OrElse(Awaitable<Result>, state, null async fallback): a faulted task");
            Assert.That(nullFaulted.Exception, Is.TypeOf<System.NullReferenceException>());
        }

        [Test]
        public void TapErrorState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.UnaryAction<Result<int, string>, string, Result<int, string>>(
                "Result.TapError with a state", Receivers,
                (r, a) => r.TapError(a, static (e, g) => g(e)),
                (r, a) => r.TapError(a, static (e, g) => g(e)),
                (t, a) => t.TapError(a, static (e, g) =>
                {
                    g(e);
                    return ManualAwaitable.Completed();
                }),
                (t, a) => t.TapError(a, static (e, g) => g(e)));
        }

        [Test]
        public void CheckState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, Result<string, string>, Result<int, string>>(
                "Result.Check with a state", Receivers, PositiveOrError,
                (r, f) => r.Check(f, static (x, g) => g(x)),
                (r, f) => r.Check(f, static (x, g) => g(x)),
                (t, f) => t.Check(f, static (x, g) => ManualAwaitable<Result<string, string>>.Completed(g(x))),
                (t, f) => t.Check(f, static (x, g) => g(x)));
        }
#endif
    }
}
