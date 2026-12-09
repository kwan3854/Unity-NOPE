using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.OrElse (docs/testing/behavior-contract.md, sections 3, 6 and 8).
    /// </summary>
    public sealed class OrElseTests
    {
        private static readonly Maybe<int>[] Receivers =
        {
            Maybe<int>.From(42),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        [Test]
        public void OrElse_Maybe_WithValue_ReturnsReceiverAndDoesNotInvokeFallback()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.OrElse(() =>
            {
                trace.Add("fallback");
                return Maybe<int>.From(100);
            });

            Expect.Equal(result, maybe);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void OrElse_Maybe_WithNone_InvokesFallbackOnceAndReturnsItsResult()
        {
            var valueTrace = new Trace();
            var fallbackValue = Maybe<int>.None.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return Maybe<int>.From(100);
            });

            Expect.Equal(fallbackValue, Maybe<int>.From(100));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[fallback()]"));

            var noneTrace = new Trace();
            var fallbackNone = Maybe<int>.None.OrElse(() =>
            {
                noneTrace.Add("fallback");
                return Maybe<int>.None;
            });

            Expect.Equal(fallbackNone, Maybe<int>.None);
            Assert.That(noneTrace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Maybe_NullFallback_ThrowsNullReferenceOnlyWhenNone()
        {
            Func<Maybe<int>> nullFallback = null;

            Expect.Equal(Maybe<int>.From(42).OrElse(nullFallback), Maybe<int>.From(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.OrElse(nullFallback));
        }

        [Test]
        public void OrElse_Maybe_FallbackThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("orElse maybe boom");
            var trace = new Trace();
            Func<Maybe<int>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.OrElse(fallback));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Result_WithValue_ReturnsSuccessAndDoesNotInvokeFallback()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(42).OrElse(() =>
            {
                trace.Add("fallback");
                return Result<int, string>.Failure("Error");
            });

            Expect.Equal(result, Result<int, string>.Success(42));
            Assert.That(trace.Count, Is.EqualTo(0));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).OrElse(() => Result<object, string>.Failure("Error"));
            Assert.That(refResult.IsSuccess, Is.True);
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void OrElse_Result_WithNone_InvokesFallbackOnceAndReturnsItsResult()
        {
            var failureTrace = new Trace();
            var failureResult = Maybe<int>.None.OrElse(() =>
            {
                failureTrace.Add("fallback");
                return Result<int, string>.Failure("Error");
            });

            Expect.Equal(failureResult, Result<int, string>.Failure("Error"));
            Assert.That(failureTrace.ToString(), Is.EqualTo("[fallback()]"));

            var successTrace = new Trace();
            var successResult = Maybe<int>.None.OrElse(() =>
            {
                successTrace.Add("fallback");
                return Result<int, string>.Success(100);
            });

            Expect.Equal(successResult, Result<int, string>.Success(100));
            Assert.That(successTrace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Result_NullFallback_ThrowsNullReferenceOnlyWhenNone()
        {
            Func<Result<int, string>> nullFallback = null;

            Expect.Equal(Maybe<int>.From(42).OrElse(nullFallback), Result<int, string>.Success(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.OrElse(nullFallback));
        }

        [Test]
        public void OrElse_Result_FallbackThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("orElse result boom");
            var trace = new Trace();
            Func<Result<int, string>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.OrElse(fallback));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void OrElse_Maybe_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Nullary<Maybe<int>, Maybe<int>, Maybe<int>>(
                "Maybe.OrElse(Func<Maybe>)",
                Receivers,
                () => Maybe<int>.From(100),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                Deviation.SynchronousThrow(58, "X1: Maybe.OrElse(Maybe, Func<UniTask<Maybe>>) is not async and throws synchronously"));
        }

        [Test]
        public void OrElse_Result_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Nullary<Maybe<int>, Result<int, string>, Result<int, string>>(
                "Maybe.OrElse(Func<Result>)",
                Receivers,
                () => Result<int, string>.Failure("fallback error"),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                Deviation.SynchronousThrow(58, "X1: Maybe.OrElse(Maybe, Func<UniTask<Result>>) is not async and throws synchronously"));
        }

        [Test]
        public void OrElse_Maybe_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(42).OrElse(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var noneAsync = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsyncNone = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None)));
            Assert.That(noneAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => Maybe<int>.From(100)));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => Maybe<int>.From(100)));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
        }

        [Test]
        public void OrElse_Maybe_UniTask_PendingInputs_AwaitedAtMostOnce_AndFallbackRunsOnlyOnNone()
        {
            var noneReceiver = new ManualUniTask<Maybe<int>>();
            var fallbackGate = new ManualUniTask<Maybe<int>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => noneReceiver.Task.OrElse(() =>
            {
                trace.Add("fallback");
                return fallbackGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "fallback ran before receiver completed");

            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before fallback task");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));

            fallbackGate.SetResult(Maybe<int>.From(100));
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(trace.Count, Is.EqualTo(1));
            Assert.That(noneReceiver.AwaitCount, Is.EqualTo(1));
            Assert.That(fallbackGate.AwaitCount, Is.EqualTo(1));

            var valueReceiver = new ManualUniTask<Maybe<int>>();
            var valueTrace = new Trace();
            var valueProbe = UniTaskProbe.Observe(() => valueReceiver.Task.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(100));
            }));
            Assert.That(valueProbe.IsPending, Is.True);
            valueReceiver.SetResult(Maybe<int>.From(42));
            Expect.Equal(valueProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
            Assert.That(valueReceiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void OrElse_Maybe_UniTask_NullFallback_AndSyncReceiverX1_Issue58()
        {
            Func<Maybe<int>> nullSync = null;
            Func<UniTask<Maybe<int>>> nullAsync = null;

            // Off-path: value receiver never invokes fallback.
            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(42).OrElse(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            // Task receiver overloads are async: null fallback faults the returned task.
            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            // Declared deviation X1 (#58): in UniTask, sync-receiver OrElse is not async, so null or throwing fallback throws synchronously.
            var syncNull = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(nullAsync));
            Assert.That(syncNull.Outcome.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(syncNull.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var boom = new InvalidOperationException("x1 maybe orElse boom");
            Func<UniTask<Maybe<int>>> throwing = () => throw boom;
            var syncThrow = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(throwing));
            Expect.Equal(syncThrow.Outcome, Outcome<Maybe<int>>.Threw(boom));
        }

        [Test]
        public void OrElse_Result_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = UniTaskProbe.Observe(() => Maybe<int>.From(42).OrElse(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var noneAsyncFail = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(noneAsyncFail.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncFail.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));

            var noneAsyncOk = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(100))));
            Assert.That(noneAsyncOk.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncOk.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(100)));

            var taskSyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => Result<int, string>.Failure("Error")));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskSyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => Result<int, string>.Failure("Error")));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));

            var taskAsyncValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskAsyncNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(100))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(100)));
        }

        [Test]
        public void OrElse_Result_UniTask_PendingInputs_AwaitedAtMostOnce_AndFallbackRunsOnlyOnNone()
        {
            var noneReceiver = new ManualUniTask<Maybe<int>>();
            var fallbackGate = new ManualUniTask<Result<int, string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => noneReceiver.Task.OrElse(() =>
            {
                trace.Add("fallback");
                return fallbackGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "fallback ran before receiver completed");

            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before fallback task");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));

            fallbackGate.SetResult(Result<int, string>.Failure("Error"));
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));
            Assert.That(trace.Count, Is.EqualTo(1));
            Assert.That(noneReceiver.AwaitCount, Is.EqualTo(1));
            Assert.That(fallbackGate.AwaitCount, Is.EqualTo(1));

            var payload = new object();
            var valueReceiver = new ManualUniTask<Maybe<object>>();
            var valueTrace = new Trace();
            var valueProbe = UniTaskProbe.Observe(() => valueReceiver.Task.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return ManualUniTask<Result<object, string>>.Completed(Result<object, string>.Failure("Error"));
            }));
            Assert.That(valueProbe.IsPending, Is.True);
            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.IsSuccess, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
            Assert.That(valueReceiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void OrElse_Result_UniTask_NullFallback_AndSyncReceiverX1_Issue58()
        {
            Func<Result<int, string>> nullSync = null;
            Func<UniTask<Result<int, string>>> nullAsync = null;

            Expect.Equal(UniTaskProbe.Observe(() => Maybe<int>.From(42).OrElse(nullAsync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullSync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Expect.Equal(UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullAsync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskSyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var taskAsyncFault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            // Declared deviation X1 (#58): in UniTask, sync-receiver OrElse is not async, so null or throwing fallback throws synchronously.
            var syncNull = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(nullAsync));
            Assert.That(syncNull.Outcome.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(syncNull.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var boom = new InvalidOperationException("x1 result orElse boom");
            Func<UniTask<Result<int, string>>> throwing = () => throw boom;
            var syncThrow = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(throwing));
            Expect.Equal(syncThrow.Outcome, Outcome<Result<int, string>>.Threw(boom));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void OrElse_Maybe_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Nullary<Maybe<int>, Maybe<int>, Maybe<int>>(
                "Maybe.OrElse(Func<Maybe>)",
                Receivers,
                () => Maybe<int>.From(100),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f));
        }

        [Test]
        public void OrElse_Result_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Nullary<Maybe<int>, Result<int, string>, Result<int, string>>(
                "Maybe.OrElse(Func<Result>)",
                Receivers,
                () => Result<int, string>.Failure("fallback error"),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f),
                (m, f) => m.OrElse(f));
        }

        [Test]
        public void OrElse_Maybe_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(42).OrElse(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var noneAsync = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(noneAsync.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsync.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var noneAsyncNone = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None)));
            Assert.That(noneAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => Maybe<int>.From(100)));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => Maybe<int>.From(100)));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(100))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
        }

        [Test]
        public void OrElse_Maybe_Awaitable_PendingInputs_AwaitedAtMostOnce_AndFallbackRunsOnlyOnNone()
        {
            var noneReceiver = new ManualAwaitable<Maybe<int>>();
            var fallbackGate = new ManualAwaitable<Maybe<int>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => noneReceiver.Task.OrElse(() =>
            {
                trace.Add("fallback");
                return fallbackGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "fallback ran before receiver completed");

            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before fallback task");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));

            fallbackGate.SetResult(Maybe<int>.From(100));
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(100)));
            Assert.That(trace.Count, Is.EqualTo(1));

            var valueReceiver = new ManualAwaitable<Maybe<int>>();
            var valueTrace = new Trace();
            var valueProbe = AwaitableProbe.Observe(() => valueReceiver.Task.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(100));
            }));
            Assert.That(valueProbe.IsPending, Is.True);
            valueReceiver.SetResult(Maybe<int>.From(42));
            Expect.Equal(valueProbe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void OrElse_Maybe_Awaitable_NullFallback_AndSyncReceiverX1_Issue58()
        {
            Func<Maybe<int>> nullSync = null;
            Func<Awaitable<Maybe<int>>> nullAsync = null;

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(42).OrElse(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullSync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullAsync)).Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            // Unlike UniTask (X1, #58), the Awaitable twin is async: null or throwing fallback returns a faulted task.
            var syncNull = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(nullAsync));
            Assert.That(syncNull.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(syncNull.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var boom = new InvalidOperationException("x1 maybe orElse boom");
            Func<Awaitable<Maybe<int>>> throwing = () => throw boom;
            var syncThrow = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(throwing));
            Expect.Equal(syncThrow.Outcome, Outcome<Maybe<int>>.Faulted(boom));
        }

        [Test]
        public void OrElse_Result_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var valueAsync = AwaitableProbe.Observe(() => Maybe<int>.From(42).OrElse(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(valueAsync.CompletedSynchronously, Is.True);
            Expect.Equal(valueAsync.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var noneAsyncFail = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(noneAsyncFail.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncFail.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));

            var noneAsyncOk = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(100))));
            Assert.That(noneAsyncOk.CompletedSynchronously, Is.True);
            Expect.Equal(noneAsyncOk.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(100)));

            var taskSyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => Result<int, string>.Failure("Error")));
            Assert.That(taskSyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncValue.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskSyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => Result<int, string>.Failure("Error")));
            Assert.That(taskSyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskSyncNone.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));

            var taskAsyncValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Failure("Error"))));
            Assert.That(taskAsyncValue.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncValue.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskAsyncNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(100))));
            Assert.That(taskAsyncNone.CompletedSynchronously, Is.True);
            Expect.Equal(taskAsyncNone.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(100)));
        }

        [Test]
        public void OrElse_Result_Awaitable_PendingInputs_AwaitedAtMostOnce_AndFallbackRunsOnlyOnNone()
        {
            var noneReceiver = new ManualAwaitable<Maybe<int>>();
            var fallbackGate = new ManualAwaitable<Result<int, string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => noneReceiver.Task.OrElse(() =>
            {
                trace.Add("fallback");
                return fallbackGate.Task;
            }));

            Assert.That(probe.IsPending, Is.True, "completed before receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "fallback ran before receiver completed");

            noneReceiver.SetResult(Maybe<int>.None);
            Assert.That(probe.IsPending, Is.True, "completed before fallback task");
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));

            fallbackGate.SetResult(Result<int, string>.Failure("Error"));
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("Error")));
            Assert.That(trace.Count, Is.EqualTo(1));

            var payload = new object();
            var valueReceiver = new ManualAwaitable<Maybe<object>>();
            var valueTrace = new Trace();
            var valueProbe = AwaitableProbe.Observe(() => valueReceiver.Task.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return ManualAwaitable<Result<object, string>>.Completed(Result<object, string>.Failure("Error"));
            }));
            Assert.That(valueProbe.IsPending, Is.True);
            valueReceiver.SetResult(Maybe<object>.From(payload));
            Assert.That(valueProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(valueProbe.Outcome.Value.IsSuccess, Is.True);
            Assert.That(valueProbe.Outcome.Value.Value, Is.SameAs(payload));
            Assert.That(valueTrace.Count, Is.EqualTo(0));
        }

        [Test]
        public void OrElse_Result_Awaitable_NullFallback_AndSyncReceiverX1_Issue58()
        {
            Func<Result<int, string>> nullSync = null;
            Func<Awaitable<Result<int, string>>> nullAsync = null;

            Expect.Equal(AwaitableProbe.Observe(() => Maybe<int>.From(42).OrElse(nullAsync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullSync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Expect.Equal(AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).OrElse(nullAsync)).Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var taskSyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullSync));
            Assert.That(taskSyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskSyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var taskAsyncFault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).OrElse(nullAsync));
            Assert.That(taskAsyncFault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(taskAsyncFault.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            // Unlike UniTask (X1, #58), the Awaitable twin is async: null or throwing fallback returns a faulted task.
            var syncNull = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(nullAsync));
            Assert.That(syncNull.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(syncNull.Outcome.Exception, Is.TypeOf<NullReferenceException>());

            var boom = new InvalidOperationException("x1 result orElse boom");
            Func<Awaitable<Result<int, string>>> throwing = () => throw boom;
            var syncThrow = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(throwing));
            Expect.Equal(syncThrow.Outcome, Outcome<Result<int, string>>.Faulted(boom));
        }
#endif
    }
}
