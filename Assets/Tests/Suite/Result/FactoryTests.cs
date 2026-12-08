using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result factories: SuccessIf, FailureIf and Of (docs/testing/behavior-contract.md, sections 5 and 8).
    /// Covers all 5 synchronous overloads and all 3 asynchronous overloads in each flavor (UniTask and
    /// Awaitable), replacing legacy Result_SuccessIf_Tests, Result_FailureIf_Tests and Result_Of_Tests.
    /// </summary>
    public sealed class FactoryTests
    {
        private static readonly bool[] BothBooleans = { true, false };
        private static readonly int[] OfValues = { 42, 0 };

        // Compares Result<int, Exception> by state and payload: exact exception instance for faults,
        // and CancellationToken for OperationCanceledException (contract X7 / Scripted.SetCanceled).
        private static readonly OutcomeComparer<Result<int, Exception>> ExceptionResultComparer =
            Compare.By<Result<int, Exception>, object[]>(r =>
                r.IsSuccess
                    ? new object[] { true, r.Value }
                    : r.Error is OperationCanceledException oce
                        ? new object[] { false, "canceled", oce.CancellationToken }
                        : new object[] { false, "fault", r.Error });

        // ---- Synchronous: SuccessIf ----------------------------------------------------------------

        [Test]
        public void SuccessIf_Bool_ReturnsSuccessWhenTrue_AndFailureWhenFalse()
        {
            Expect.Equal(Result.SuccessIf(true, 42, "err"), Result<int, string>.Success(42), "condition true");
            Expect.Equal(Result.SuccessIf(false, 42, "err"), Result<int, string>.Failure("err"), "condition false");
            Expect.Equal(Result.SuccessIf<string, string>(true, null, "err"), Result<string, string>.Success(null), "null success payload");
            Expect.Equal(Result.SuccessIf<string, string>(false, "ok", null), Result<string, string>.Failure(null), "null error payload");
        }

        [Test]
        public void SuccessIf_Func_InvokesConditionOnce_AndBranchesOnItsResult()
        {
            var traceTrue = new Trace();
            var ok = Result.SuccessIf(() =>
            {
                traceTrue.Add("condition");
                return true;
            }, 42, "err");
            Expect.Equal(ok, Result<int, string>.Success(42));
            Assert.That(traceTrue.ToString(), Is.EqualTo("[condition()]"));

            var traceFalse = new Trace();
            var fail = Result.SuccessIf(() =>
            {
                traceFalse.Add("condition");
                return false;
            }, 42, "err");
            Expect.Equal(fail, Result<int, string>.Failure("err"));
            Assert.That(traceFalse.ToString(), Is.EqualTo("[condition()]"));
        }

        [Test]
        public void SuccessIf_Func_NullOrThrowingCondition_PropagatesUnchanged()
        {
            Func<bool> nullCondition = null;
            Assert.Throws<NullReferenceException>(() => Result.SuccessIf(nullCondition, 42, "err"));

            var boom = new InvalidOperationException("condition boom");
            Func<bool> throwingCondition = () => throw boom;
            var caught = Assert.Throws<InvalidOperationException>(() => Result.SuccessIf(throwingCondition, 42, "err"));
            Assert.That(caught, Is.SameAs(boom));
        }

        // ---- Synchronous: FailureIf ----------------------------------------------------------------

        [Test]
        public void FailureIf_Bool_ReturnsFailureWhenTrue_AndSuccessWhenFalse()
        {
            Expect.Equal(Result.FailureIf(true, 42, "err"), Result<int, string>.Failure("err"), "condition true");
            Expect.Equal(Result.FailureIf(false, 42, "err"), Result<int, string>.Success(42), "condition false");
            Expect.Equal(Result.FailureIf<string, string>(true, "ok", null), Result<string, string>.Failure(null), "null error payload");
            Expect.Equal(Result.FailureIf<string, string>(false, null, "err"), Result<string, string>.Success(null), "null success payload");
        }

        [Test]
        public void FailureIf_Func_InvokesConditionOnce_AndBranchesOnItsResult()
        {
            var traceTrue = new Trace();
            var fail = Result.FailureIf(() =>
            {
                traceTrue.Add("condition");
                return true;
            }, 42, "err");
            Expect.Equal(fail, Result<int, string>.Failure("err"));
            Assert.That(traceTrue.ToString(), Is.EqualTo("[condition()]"));

            var traceFalse = new Trace();
            var ok = Result.FailureIf(() =>
            {
                traceFalse.Add("condition");
                return false;
            }, 42, "err");
            Expect.Equal(ok, Result<int, string>.Success(42));
            Assert.That(traceFalse.ToString(), Is.EqualTo("[condition()]"));
        }

        [Test]
        public void FailureIf_Func_NullOrThrowingCondition_PropagatesUnchanged()
        {
            Func<bool> nullCondition = null;
            Assert.Throws<NullReferenceException>(() => Result.FailureIf(nullCondition, 42, "err"));

            var boom = new InvalidOperationException("condition boom");
            Func<bool> throwingCondition = () => throw boom;
            var caught = Assert.Throws<InvalidOperationException>(() => Result.FailureIf(throwingCondition, 42, "err"));
            Assert.That(caught, Is.SameAs(boom));
        }

        // ---- Synchronous: Of -----------------------------------------------------------------------

        [Test]
        public void Of_Success_ReturnsValue_InvokesFunctionOnce_AndDoesNotCallConverter()
        {
            var trace = new Trace();
            var result = Result.Of(() =>
            {
                trace.Add("func");
                return 42;
            }, ex =>
            {
                trace.Add("converter", ex.Message);
                return "err";
            });

            Expect.Equal(result, Result<int, string>.Success(42));
            Assert.That(trace.ToString(), Is.EqualTo("[func()]"));
        }

        [Test]
        public void Of_ThrowingFunction_PassesThrownInstanceToConverterOnce()
        {
            var boom = new InvalidOperationException("of boom");
            Exception seen = null;
            var trace = new Trace();
            Func<int> throwing = () =>
            {
                trace.Add("func");
                throw boom;
            };

            var result = Result.Of(throwing, ex =>
            {
                trace.Add("converter");
                seen = ex;
                return "converted:" + ex.Message;
            });

            Expect.Equal(result, Result<int, string>.Failure("converted:of boom"));
            Assert.That(seen, Is.SameAs(boom), "F01: converter must receive the exact thrown instance");
            Assert.That(trace.ToString(), Is.EqualTo("[func(), converter()]"));
        }

        [Test]
        public void Of_ThrowingConverter_PropagatesUnchanged_AndNullConverterOnlyThrowsOnException()
        {
            var converterBoom = new ArgumentException("converter boom");
            Func<int> throwing = () => throw new InvalidOperationException("inner");
            Func<Exception, string> throwingConverter = ex => throw converterBoom;

            var caught = Assert.Throws<ArgumentException>(() => Result.Of(throwing, throwingConverter));
            Assert.That(caught, Is.SameAs(converterBoom));

            Func<Exception, string> nullConverter = null;
            Expect.Equal(Result.Of(() => 42, nullConverter), Result<int, string>.Success(42), "null converter unused on success");
            Assert.Throws<NullReferenceException>(() => Result.Of(throwing, nullConverter));
        }

        [Test]
        public void Of_NullFunction_IsConvertedIntoAFailure()
        {
            Func<int> nullFunc = null;
            Exception seen = null;
            var trace = new Trace();

            var result = Result.Of(nullFunc, ex =>
            {
                trace.Add("converter");
                seen = ex;
                return ex.GetType().Name;
            });

            Expect.Equal(result, Result<int, string>.Failure("NullReferenceException"));
            Assert.That(seen, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[converter()]"));
        }

        [Test]
        public void Of_Cancellation_IsConvertedIntoAFailure_Issue59()
        {
            // Declared deviation X2 (#59): OperationCanceledException is caught and passed to errorConverter.
            var token = CancelTokens.Create("sync of cancel");
            var canceled = new OperationCanceledException("canceled", token);
            Exception seen = null;
            Func<int> canceling = () => throw canceled;

            var result = Result.Of(canceling, ex =>
            {
                seen = ex;
                return "canceled:" + ex.GetType().Name;
            });

            Expect.Equal(result, Result<int, string>.Failure("canceled:OperationCanceledException"));
            Assert.That(seen, Is.SameAs(canceled));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void SuccessIf_UniTask_SyncEqualsAsync_ForEveryAsyncMode()
        {
            UniTaskEquivalence.Factory<bool, Result<int, string>>(
                "Result.SuccessIf",
                BothBooleans,
                condition => Result.SuccessIf(condition, 42, "err"),
                condition => Result.SuccessIf(condition, 42, "err"));
        }

        [Test]
        public void SuccessIf_UniTask_NullCondition_ReturnsFaultedTask()
        {
            Func<UniTask<bool>> nullCondition = null;
            var probe = UniTaskProbe.Observe(() => Result.SuccessIf(nullCondition, 42, "err"));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void FailureIf_UniTask_SyncEqualsAsync_ForEveryAsyncMode()
        {
            UniTaskEquivalence.Factory<bool, Result<int, string>>(
                "Result.FailureIf",
                BothBooleans,
                condition => Result.FailureIf(condition, 42, "err"),
                condition => Result.FailureIf(condition, 42, "err"));
        }

        [Test]
        public void FailureIf_UniTask_NullCondition_ReturnsFaultedTask()
        {
            Func<UniTask<bool>> nullCondition = null;
            var probe = UniTaskProbe.Observe(() => Result.FailureIf(nullCondition, 42, "err"));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void Of_UniTask_SyncEqualsAsync_ForEveryAsyncMode()
        {
            UniTaskEquivalence.Factory<int, Result<int, Exception>>(
                "Result.Of",
                OfValues,
                func => Result.Of(func, ex => ex),
                func => Result.Of(func, ex => ex),
                ExceptionResultComparer);
        }

        [Test]
        public void Of_UniTask_SyncEqualsAsync_WhenConverterThrows()
        {
            var converterBoom = new ArgumentException("async converter boom");
            Func<Exception, string> throwingConverter = ex => throw converterBoom;

            UniTaskEquivalence.Factory<int, Result<int, string>>(
                "Result.Of (throwing converter)",
                OfValues,
                func => Result.Of(func, throwingConverter),
                func => Result.Of(func, throwingConverter));
        }

        [Test]
        public void Of_UniTask_PendingSuccess_InvokesFunctionOnce_AndDoesNotCallConverter()
        {
            var source = new ManualUniTask<int>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => Result.Of(() =>
            {
                trace.Add("func");
                return source.Task;
            }, ex =>
            {
                trace.Add("converter");
                return "err";
            }));

            Assert.That(probe.IsPending, Is.True, "completed before awaited task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[func()]"));

            source.SetResult(42);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[func()]"));
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Of_UniTask_FaultOrSyncThrow_PassesExactExceptionInstanceToConverterOnce()
        {
            // Pending fault
            var pendingSource = new ManualUniTask<int>();
            var pendingBoom = new InvalidOperationException("pending fault");
            Exception pendingSeen = null;
            var pendingTrace = new Trace();

            var pendingProbe = UniTaskProbe.Observe(() => Result.Of(() =>
            {
                pendingTrace.Add("func");
                return pendingSource.Task;
            }, ex =>
            {
                pendingTrace.Add("converter");
                pendingSeen = ex;
                return "pending:" + ex.Message;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            pendingSource.SetException(pendingBoom);

            Expect.Equal(pendingProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("pending:pending fault")));
            Assert.That(pendingSeen, Is.SameAs(pendingBoom), "F02: converter must receive the exact fault instance");
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[func(), converter()]"));
            Assert.That(pendingSource.AwaitCount, Is.EqualTo(1));

            // Synchronous throw before returning task
            var syncBoom = new InvalidOperationException("sync throw");
            Exception syncSeen = null;
            var syncTrace = new Trace();
            Func<UniTask<int>> throwing = () =>
            {
                syncTrace.Add("func");
                throw syncBoom;
            };

            var syncProbe = UniTaskProbe.Observe(() => Result.Of(throwing, ex =>
            {
                syncTrace.Add("converter");
                syncSeen = ex;
                return "sync:" + ex.Message;
            }));

            Expect.Equal(syncProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("sync:sync throw")));
            Assert.That(syncSeen, Is.SameAs(syncBoom), "converter must receive the exact synchronously thrown instance");
            Assert.That(syncTrace.ToString(), Is.EqualTo("[func(), converter()]"));
        }

        [Test]
        public void Of_UniTask_NullFunction_IsConverted_AndNullConverterOnlyFaultsOnException()
        {
            Func<UniTask<int>> nullFunc = null;
            Exception seen = null;
            var trace = new Trace();

            var nul = UniTaskProbe.Observe(() => Result.Of(nullFunc, ex =>
            {
                trace.Add("converter");
                seen = ex;
                return ex.GetType().Name;
            }));

            Expect.Equal(nul.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException")));
            Assert.That(seen, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[converter()]"));

            Func<Exception, string> nullConverter = null;
            var ok = UniTaskProbe.Observe(() => Result.Of(() => ManualUniTask<int>.Completed(42), nullConverter));
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var faulted = UniTaskProbe.Observe(() => Result.Of(() => ManualUniTask<int>.Faulted(new InvalidOperationException("inner")), nullConverter));
            Assert.That(faulted.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(faulted.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void Of_UniTask_Cancellation_IsConvertedIntoAFailure_Issue59()
        {
            // Declared deviation X2 (#59): both a canceled task and a thrown OperationCanceledException
            // are converted into a failure rather than canceling the returned task.
            var taskToken = CancelTokens.Create("unitask of cancel");
            var pending = new ManualUniTask<int>();
            Exception seenFromTask = null;
            var trace = new Trace();

            var taskProbe = UniTaskProbe.Observe(() => Result.Of(() =>
            {
                trace.Add("func");
                return pending.Task;
            }, ex =>
            {
                trace.Add("converter");
                seenFromTask = ex;
                return "canceled";
            }));

            Assert.That(taskProbe.IsPending, Is.True);
            pending.SetCanceled(taskToken);

            Expect.Equal(taskProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("canceled")));
            Assert.That(seenFromTask, Is.InstanceOf<OperationCanceledException>());
            Assert.That(((OperationCanceledException)seenFromTask).CancellationToken, Is.EqualTo(taskToken));
            Assert.That(trace.ToString(), Is.EqualTo("[func(), converter()]"));

            // Sync throw of OperationCanceledException: exact instance reaches the converter (contract X7).
            var syncToken = CancelTokens.Create("unitask of sync cancel");
            var thrown = new OperationCanceledException("custom", syncToken);
            Exception seenFromThrow = null;
            Func<UniTask<int>> throwing = () => throw thrown;

            var throwProbe = UniTaskProbe.Observe(() => Result.Of(throwing, ex =>
            {
                seenFromThrow = ex;
                return "sync-canceled";
            }));

            Expect.Equal(throwProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("sync-canceled")));
            Assert.That(seenFromThrow, Is.SameAs(thrown));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void SuccessIf_Awaitable_SyncEqualsAsync_ForEveryAsyncMode()
        {
            AwaitableEquivalence.Factory<bool, Result<int, string>>(
                "Result.SuccessIf",
                BothBooleans,
                condition => Result.SuccessIf(condition, 42, "err"),
                condition => Result.SuccessIf(condition, 42, "err"));
        }

        [Test]
        public void SuccessIf_Awaitable_NullCondition_ReturnsFaultedTask()
        {
            Func<Awaitable<bool>> nullCondition = null;
            var probe = AwaitableProbe.Observe(() => Result.SuccessIf(nullCondition, 42, "err"));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void FailureIf_Awaitable_SyncEqualsAsync_ForEveryAsyncMode()
        {
            AwaitableEquivalence.Factory<bool, Result<int, string>>(
                "Result.FailureIf",
                BothBooleans,
                condition => Result.FailureIf(condition, 42, "err"),
                condition => Result.FailureIf(condition, 42, "err"));
        }

        [Test]
        public void FailureIf_Awaitable_NullCondition_ReturnsFaultedTask()
        {
            Func<Awaitable<bool>> nullCondition = null;
            var probe = AwaitableProbe.Observe(() => Result.FailureIf(nullCondition, 42, "err"));

            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(probe.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void Of_Awaitable_SyncEqualsAsync_ForEveryAsyncMode()
        {
            AwaitableEquivalence.Factory<int, Result<int, Exception>>(
                "Result.Of",
                OfValues,
                func => Result.Of(func, ex => ex),
                func => Result.Of(func, ex => ex),
                ExceptionResultComparer);
        }

        [Test]
        public void Of_Awaitable_SyncEqualsAsync_WhenConverterThrows()
        {
            var converterBoom = new ArgumentException("async converter boom");
            Func<Exception, string> throwingConverter = ex => throw converterBoom;

            AwaitableEquivalence.Factory<int, Result<int, string>>(
                "Result.Of (throwing converter)",
                OfValues,
                func => Result.Of(func, throwingConverter),
                func => Result.Of(func, throwingConverter));
        }

        [Test]
        public void Of_Awaitable_PendingSuccess_InvokesFunctionOnce_AndDoesNotCallConverter()
        {
            var source = new ManualAwaitable<int>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => Result.Of(() =>
            {
                trace.Add("func");
                return source.Task;
            }, ex =>
            {
                trace.Add("converter");
                return "err";
            }));

            Assert.That(probe.IsPending, Is.True, "completed before awaited task completed");
            Assert.That(trace.ToString(), Is.EqualTo("[func()]"));

            source.SetResult(42);

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[func()]"));
        }

        [Test]
        public void Of_Awaitable_FaultOrSyncThrow_PassesExactExceptionInstanceToConverterOnce()
        {
            // Pending fault
            var pendingSource = new ManualAwaitable<int>();
            var pendingBoom = new InvalidOperationException("pending fault");
            Exception pendingSeen = null;
            var pendingTrace = new Trace();

            var pendingProbe = AwaitableProbe.Observe(() => Result.Of(() =>
            {
                pendingTrace.Add("func");
                return pendingSource.Task;
            }, ex =>
            {
                pendingTrace.Add("converter");
                pendingSeen = ex;
                return "pending:" + ex.Message;
            }));

            Assert.That(pendingProbe.IsPending, Is.True);
            pendingSource.SetException(pendingBoom);

            Expect.Equal(pendingProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("pending:pending fault")));
            Assert.That(pendingSeen, Is.SameAs(pendingBoom), "Awaitable twin of F02: converter must receive the exact fault instance");
            Assert.That(pendingTrace.ToString(), Is.EqualTo("[func(), converter()]"));

            // Synchronous throw before returning task
            var syncBoom = new InvalidOperationException("sync throw");
            Exception syncSeen = null;
            var syncTrace = new Trace();
            Func<Awaitable<int>> throwing = () =>
            {
                syncTrace.Add("func");
                throw syncBoom;
            };

            var syncProbe = AwaitableProbe.Observe(() => Result.Of(throwing, ex =>
            {
                syncTrace.Add("converter");
                syncSeen = ex;
                return "sync:" + ex.Message;
            }));

            Expect.Equal(syncProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("sync:sync throw")));
            Assert.That(syncSeen, Is.SameAs(syncBoom), "converter must receive the exact synchronously thrown instance");
            Assert.That(syncTrace.ToString(), Is.EqualTo("[func(), converter()]"));
        }

        [Test]
        public void Of_Awaitable_NullFunction_IsConverted_AndNullConverterOnlyFaultsOnException()
        {
            Func<Awaitable<int>> nullFunc = null;
            Exception seen = null;
            var trace = new Trace();

            var nul = AwaitableProbe.Observe(() => Result.Of(nullFunc, ex =>
            {
                trace.Add("converter");
                seen = ex;
                return ex.GetType().Name;
            }));

            Expect.Equal(nul.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("NullReferenceException")));
            Assert.That(seen, Is.TypeOf<NullReferenceException>());
            Assert.That(trace.ToString(), Is.EqualTo("[converter()]"));

            Func<Exception, string> nullConverter = null;
            var ok = AwaitableProbe.Observe(() => Result.Of(() => ManualAwaitable<int>.Completed(42), nullConverter));
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var faulted = AwaitableProbe.Observe(() => Result.Of(() => ManualAwaitable<int>.Faulted(new InvalidOperationException("inner")), nullConverter));
            Assert.That(faulted.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(faulted.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void Of_Awaitable_Cancellation_IsConvertedIntoAFailure_Issue59()
        {
            // Declared deviation X2 (#59): both a canceled task and a thrown OperationCanceledException
            // are converted into a failure rather than canceling the returned task.
            var taskToken = CancelTokens.Create("awaitable of cancel");
            var pending = new ManualAwaitable<int>();
            Exception seenFromTask = null;
            var trace = new Trace();

            var taskProbe = AwaitableProbe.Observe(() => Result.Of(() =>
            {
                trace.Add("func");
                return pending.Task;
            }, ex =>
            {
                trace.Add("converter");
                seenFromTask = ex;
                return "canceled";
            }));

            Assert.That(taskProbe.IsPending, Is.True);
            pending.SetCanceled(taskToken);

            Expect.Equal(taskProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("canceled")));
            Assert.That(seenFromTask, Is.InstanceOf<OperationCanceledException>());
            Assert.That(((OperationCanceledException)seenFromTask).CancellationToken, Is.EqualTo(taskToken));
            Assert.That(trace.ToString(), Is.EqualTo("[func(), converter()]"));

            // Sync throw of OperationCanceledException: exact instance reaches the converter.
            var syncToken = CancelTokens.Create("awaitable of sync cancel");
            var thrown = new OperationCanceledException("custom", syncToken);
            Exception seenFromThrow = null;
            Func<Awaitable<int>> throwing = () => throw thrown;

            var throwProbe = AwaitableProbe.Observe(() => Result.Of(throwing, ex =>
            {
                seenFromThrow = ex;
                return "sync-canceled";
            }));

            Expect.Equal(throwProbe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("sync-canceled")));
            Assert.That(seenFromThrow, Is.SameAs(thrown));
        }
#endif
    }
}
