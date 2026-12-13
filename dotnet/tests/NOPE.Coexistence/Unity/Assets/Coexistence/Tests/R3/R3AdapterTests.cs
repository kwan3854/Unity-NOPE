using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NOPE.R3;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using R3;
using Unit = NOPE.Runtime.Core.Unit;

namespace Coexistence.Tests.R3
{
    /// <summary>
    /// Behavioral tests for the <c>NOPE.R3</c> adapter assembly (#88). Shared between .NET
    /// (<c>NOPE.R3.Tests</c>, net8.0 and net9.0) and Unity (<c>NOPE.Coexistence.Tests</c>).
    /// </summary>
    [TestFixture]
    public sealed class R3AdapterTests
    {
        [Test]
        public void WhereSuccess_EmitsOnlySuccessValues_AndForwardsErrorsAndCompletion()
        {
            using var subject = new Subject<Result<int, string>>();
            var values = new List<int>();
            var resumed = new List<Exception>();
            global::R3.Result? completed = null;

            using (subject.WhereSuccess().Subscribe(
                values.Add,
                resumed.Add,
                r => completed = r))
            {
                subject.OnNext(Result<int, string>.Success(1));
                subject.OnNext(Result<int, string>.Failure("e1"));
                subject.OnNext(Result<int, string>.Success(2));
                var ex = new InvalidOperationException("resume");
                subject.OnErrorResume(ex);
                subject.OnNext(Result<int, string>.Success(3));
                subject.OnCompleted();

                Assert.That(values, Is.EqualTo(new[] { 1, 2, 3 }));
                Assert.That(resumed, Is.EqualTo(new[] { ex }));
                Assert.That(completed.HasValue && completed.Value.IsSuccess, Is.True);
            }
        }

        [Test]
        public void WhereSuccess_DisposeStopsReceiving_AndNullSourceThrows()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).WhereSuccess());

            using var subject = new Subject<Result<int, string>>();
            var count = 0;
            var sub = subject.WhereSuccess().Subscribe(_ => count++);
            subject.OnNext(1);
            sub.Dispose();
            subject.OnNext(2);

            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void WhereFailure_EmitsOnlyErrors_AndForwardsCompletionFailure()
        {
            using var subject = new Subject<Result<int, string>>();
            var errors = new List<string>();
            var resumed = new List<Exception>();
            global::R3.Result? completed = null;

            using (subject.WhereFailure().Subscribe(
                errors.Add,
                resumed.Add,
                r => completed = r))
            {
                subject.OnNext(1);
                subject.OnNext("e1");
                subject.OnNext(2);
                subject.OnNext("e2");
                var resumeEx = new ArgumentException("resume");
                subject.OnErrorResume(resumeEx);
                var terminalEx = new InvalidOperationException("done");
                subject.OnCompleted(global::R3.Result.Failure(terminalEx));

                Assert.That(errors, Is.EqualTo(new[] { "e1", "e2" }));
                Assert.That(resumed, Is.EqualTo(new[] { resumeEx }));
                Assert.That(completed.HasValue && completed.Value.IsFailure, Is.True);
                Assert.That(completed.Value.Exception, Is.SameAs(terminalEx));
            }

            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).WhereFailure());
        }

        [Test]
        public void SelectSuccess_TransformsSuccesses_SkipsFailures_AndRoutesExceptionsToOnErrorResume()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SelectSuccess(x => x + 1));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SelectSuccess<int, int, string>(null));

            using var subject = new Subject<Result<int, string>>();
            var items = new List<Result<int, string>>();
            var resumed = new List<Exception>();
            var calls = 0;

            using (subject.SelectSuccess(x =>
            {
                calls++;
                if (x == 0) throw new InvalidOperationException("zero");
                return x * 10;
            }).Subscribe(items.Add, resumed.Add, _ => { }))
            {
                subject.OnNext(2);
                subject.OnNext("bad");
                subject.OnNext(0);
                subject.OnNext(3);

                Assert.That(calls, Is.EqualTo(3));
                Assert.That(items, Is.EqualTo(new[]
                {
                    Result<int, string>.Success(20),
                    Result<int, string>.Failure("bad"),
                    Result<int, string>.Success(30),
                }));
                Assert.That(resumed, Has.Count.EqualTo(1));
                Assert.That(resumed[0].Message, Is.EqualTo("zero"));
            }
        }

        [Test]
        public void SelectSuccessWithState_PassesStateWithoutClosure_AndValidatesArguments()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SelectSuccess(5, static (x, s) => x + s));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SelectSuccess<int, int, string, int>(5, null));

            using var subject = new Subject<Result<int, string>>();
            var items = new List<Result<int, string>>();
            var resumed = new List<Exception>();
            global::R3.Result? completed = null;

            using (subject.SelectSuccess(10, static (x, factor) => x * factor).Subscribe(items.Add, resumed.Add, r => completed = r))
            {
                subject.OnNext(3);
                subject.OnNext("err");
                var ex = new InvalidOperationException("upstream");
                subject.OnErrorResume(ex);
                subject.OnCompleted();

                Assert.That(items, Is.EqualTo(new[]
                {
                    Result<int, string>.Success(30),
                    Result<int, string>.Failure("err"),
                }));
                Assert.That(resumed, Is.EqualTo(new[] { ex }));
                Assert.That(completed.HasValue && completed.Value.IsSuccess, Is.True);
            }
        }

        [Test]
        public void BindSuccess_PlainAndState_ChainsResultsAndShortCircuitsFailures()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).BindSuccess(x => Result<int, string>.Success(x)));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().BindSuccess<int, int, string>(null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).BindSuccess(1, static (x, s) => Result<int, string>.Success(x + s)));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().BindSuccess<int, int, string, int>(1, null));

            using var subject = new Subject<Result<int, string>>();
            var plain = new List<Result<int, string>>();
            var withState = new List<Result<int, string>>();
            var calls = 0;

            using var d1 = subject.BindSuccess(x =>
            {
                calls++;
                return x > 0 ? Result<int, string>.Success(x * 2) : Result<int, string>.Failure("non-positive");
            }).Subscribe(plain.Add);

            using var d2 = subject.BindSuccess(100, static (x, offset) =>
                x > 0 ? Result<int, string>.Success(x + offset) : Result<int, string>.Failure("non-positive"))
                .Subscribe(withState.Add);

            subject.OnNext(5);
            subject.OnNext(-1);
            subject.OnNext("already-failed");

            Assert.That(calls, Is.EqualTo(2));
            Assert.That(plain, Is.EqualTo(new[]
            {
                Result<int, string>.Success(10),
                Result<int, string>.Failure("non-positive"),
                Result<int, string>.Failure("already-failed"),
            }));
            Assert.That(withState, Is.EqualTo(new[]
            {
                Result<int, string>.Success(105),
                Result<int, string>.Failure("non-positive"),
                Result<int, string>.Failure("already-failed"),
            }));
        }

        [Test]
        public void BindAwait_BypassesFailuresAndSupportsAwaitOperationSwitch()
        {
            Assert.Throws<ArgumentNullException>(() =>
                ((Observable<Result<int, string>>)null).BindAwait((x, ct) => new ValueTask<Result<int, string>>(x)));
            Assert.Throws<ArgumentNullException>(() =>
                Observable.Empty<Result<int, string>>().BindAwait<int, int, string>(null));

            // Synchronous ValueTask completion + failure bypass.
            using var syncSubject = new Subject<Result<int, string>>();
            var syncItems = new List<Result<int, string>>();
            var binderCalls = 0;

            using var ds1 = syncSubject.BindAwait((x, _) =>
            {
                binderCalls++;
                return new ValueTask<Result<int, string>>(x > 0 ? Result<int, string>.Success(x * 3) : Result<int, string>.Failure("neg"));
            }).Subscribe(syncItems.Add);

            syncSubject.OnNext(2);
            syncSubject.OnNext("upstream-err");
            syncSubject.OnNext(-4);

            Assert.That(binderCalls, Is.EqualTo(2));
            Assert.That(syncItems, Is.EqualTo(new[]
            {
                Result<int, string>.Success(6),
                Result<int, string>.Failure("upstream-err"),
                Result<int, string>.Failure("neg"),
            }));

            // Pending async step with AwaitOperation.Switch cancels the first in-flight token.
            using var switchSubject = new Subject<Result<int, string>>();
            var firstTcs = new TaskCompletionSource<Result<int, string>>();
            var secondTcs = new TaskCompletionSource<Result<int, string>>();
            var firstCanceled = false;
            var emitted = new List<Result<int, string>>();

            using (switchSubject.BindAwait(
                (x, ct) =>
                {
                    if (x == 1)
                    {
                        ct.Register(() =>
                        {
                            firstCanceled = true;
                            firstTcs.TrySetCanceled(ct);
                        });
                        return new ValueTask<Result<int, string>>(firstTcs.Task);
                    }

                    return new ValueTask<Result<int, string>>(secondTcs.Task);
                },
                AwaitOperation.Switch).Subscribe(emitted.Add))
            {
                switchSubject.OnNext(1);
                switchSubject.OnNext(2);
                Assert.That(firstCanceled, Is.True);

                secondTcs.SetResult(Result<int, string>.Success(200));
                Assert.That(emitted, Is.EqualTo(new[] { Result<int, string>.Success(200) }));
            }
        }

        [Test]
        public void BindAwait_DefaultCancelOnCompletedFalse_DrainsInFlightAndQueuedFailureOnSourceComplete()
        {
            // Default cancelOnCompleted = false (matching R3 1.2.0+): completing the source while a binder is
            // pending must drain both the in-flight item and any queued failures before completing downstream.
            using var subject = new Subject<Result<int, string>>();
            var pendingTcs = new TaskCompletionSource<Result<int, string>>();
            var items = new List<Result<int, string>>();
            var tokenCanceled = false;
            global::R3.Result? completed = null;

            using (subject.BindAwait((x, ct) =>
            {
                ct.Register(() =>
                {
                    tokenCanceled = true;
                    pendingTcs.TrySetCanceled(ct);
                });
                return new ValueTask<Result<int, string>>(pendingTcs.Task);
            }).Subscribe(items.Add, r => completed = r))
            {
                subject.OnNext(Result<int, string>.Success(21));
                subject.OnNext(Result<int, string>.Failure("queued-err"));
                subject.OnCompleted();

                Assert.That(tokenCanceled, Is.False);
                Assert.That(completed, Is.Null);
                Assert.That(items, Is.Empty);

                pendingTcs.SetResult(Result<int, string>.Success(42));

                Assert.That(items, Is.EqualTo(new[]
                {
                    Result<int, string>.Success(42),
                    Result<int, string>.Failure("queued-err"),
                }));
                Assert.That(completed.HasValue && completed.Value.IsSuccess, Is.True);
            }

            // Explicit cancelOnCompleted: true cancels the in-flight binder token and drops queued items.
            using var cancelSubject = new Subject<Result<int, string>>();
            var cancelTcs = new TaskCompletionSource<Result<int, string>>();
            var canceledOnComplete = false;
            var cancelItems = new List<Result<int, string>>();
            global::R3.Result? cancelCompleted = null;

            using (cancelSubject.BindAwait(
                (x, ct) =>
                {
                    ct.Register(() =>
                    {
                        canceledOnComplete = true;
                        cancelTcs.TrySetCanceled(ct);
                    });
                    return new ValueTask<Result<int, string>>(cancelTcs.Task);
                },
                cancelOnCompleted: true).Subscribe(cancelItems.Add, r => cancelCompleted = r))
            {
                cancelSubject.OnNext(Result<int, string>.Success(21));
                cancelSubject.OnNext(Result<int, string>.Failure("dropped-err"));
                cancelSubject.OnCompleted();

                Assert.That(canceledOnComplete, Is.True);
                Assert.That(cancelItems, Is.Empty);
                Assert.That(cancelCompleted.HasValue && cancelCompleted.Value.IsSuccess, Is.True);
            }
        }

        [Test]
        public void BindAwait_DropSwitchFailureAndDispose_FollowR3SchedulerSemantics()
        {
            // Under AwaitOperation.Drop, a failure arriving while a success is in flight is dropped by the scheduler.
            using var dropSubject = new Subject<Result<int, string>>();
            var dropTcs = new TaskCompletionSource<Result<int, string>>();
            var dropItems = new List<Result<int, string>>();

            using (dropSubject.BindAwait(
                (x, _) => new ValueTask<Result<int, string>>(dropTcs.Task),
                AwaitOperation.Drop).Subscribe(dropItems.Add))
            {
                dropSubject.OnNext(Result<int, string>.Success(1));
                dropSubject.OnNext(Result<int, string>.Failure("dropped-while-busy"));
                dropTcs.SetResult(Result<int, string>.Success(2));

                Assert.That(dropItems, Is.EqualTo(new[] { Result<int, string>.Success(2) }));
            }

            // Under AwaitOperation.Switch, a failure arriving while a success is in flight cancels the binder and emits the failure.
            using var switchSubject = new Subject<Result<int, string>>();
            var switchTcs = new TaskCompletionSource<Result<int, string>>();
            var switchCanceled = false;
            var switchItems = new List<Result<int, string>>();

            using (switchSubject.BindAwait(
                (x, ct) =>
                {
                    ct.Register(() =>
                    {
                        switchCanceled = true;
                        switchTcs.TrySetCanceled(ct);
                    });
                    return new ValueTask<Result<int, string>>(switchTcs.Task);
                },
                AwaitOperation.Switch).Subscribe(switchItems.Add))
            {
                switchSubject.OnNext(Result<int, string>.Success(1));
                switchSubject.OnNext(Result<int, string>.Failure("preempt"));

                Assert.That(switchCanceled, Is.True);
                Assert.That(switchItems, Is.EqualTo(new[] { Result<int, string>.Failure("preempt") }));
            }

            // Disposing the subscription cancels the in-flight binder's CancellationToken.
            using var disposeSubject = new Subject<Result<int, string>>();
            var disposeTcs = new TaskCompletionSource<Result<int, string>>();
            var disposeCanceled = false;
            var disposeItems = new List<Result<int, string>>();

            var sub = disposeSubject.BindAwait((x, ct) =>
            {
                ct.Register(() =>
                {
                    disposeCanceled = true;
                    disposeTcs.TrySetCanceled(ct);
                });
                return new ValueTask<Result<int, string>>(disposeTcs.Task);
            }).Subscribe(disposeItems.Add);

            disposeSubject.OnNext(Result<int, string>.Success(1));
            sub.Dispose();

            Assert.That(disposeCanceled, Is.True);
            Assert.That(disposeItems, Is.Empty);
        }

        [Test]
        public void DoSuccessAndDoFailure_PlainAndState_InvokeSideEffectsAndForwardItemsUnchanged()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).DoSuccess(_ => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().DoSuccess(null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).DoSuccess(1, static (_, _) => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().DoSuccess<int, string, int>(1, null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).DoFailure(_ => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().DoFailure(null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).DoFailure(1, static (_, _) => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().DoFailure<int, string, int>(1, null));

            using var subject = new Subject<Result<int, string>>();
            var tappedOk = new List<int>();
            var tappedOkState = new List<int>();
            var tappedErr = new List<string>();
            var tappedErrState = new List<string>();
            var downstream = new List<Result<int, string>>();

            using (subject
                .DoSuccess(tappedOk.Add)
                .DoSuccess(tappedOkState, static (x, list) => list.Add(x * 10))
                .DoFailure(tappedErr.Add)
                .DoFailure(tappedErrState, static (e, list) => list.Add("s:" + e))
                .Subscribe(downstream.Add))
            {
                subject.OnNext(4);
                subject.OnNext("boom");
                subject.OnNext(5);

                Assert.That(tappedOk, Is.EqualTo(new[] { 4, 5 }));
                Assert.That(tappedOkState, Is.EqualTo(new[] { 40, 50 }));
                Assert.That(tappedErr, Is.EqualTo(new[] { "boom" }));
                Assert.That(tappedErrState, Is.EqualTo(new[] { "s:boom" }));
                Assert.That(downstream, Is.EqualTo(new[]
                {
                    Result<int, string>.Success(4),
                    Result<int, string>.Failure("boom"),
                    Result<int, string>.Success(5),
                }));
            }
        }

        [Test]
        public void SelectFailure_PlainAndState_TransformsFailuresAndSkipsSuccesses()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SelectFailure(e => e.Length));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SelectFailure<int, string, int>(null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SelectFailure(1, static (e, s) => e.Length + s));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SelectFailure<int, string, int, int>(1, null));

            using var subject = new Subject<Result<int, string>>();
            var plain = new List<Result<int, int>>();
            var withState = new List<Result<int, int>>();
            var calls = 0;

            using var d1 = subject.SelectFailure(e =>
            {
                calls++;
                return e.Length;
            }).Subscribe(plain.Add);
            using var d2 = subject.SelectFailure(10, static (e, add) => e.Length + add).Subscribe(withState.Add);

            subject.OnNext(7);
            subject.OnNext("abc");
            subject.OnNext("hello");

            Assert.That(calls, Is.EqualTo(2));
            Assert.That(plain, Is.EqualTo(new[]
            {
                Result<int, int>.Success(7),
                Result<int, int>.Failure(3),
                Result<int, int>.Failure(5),
            }));
            Assert.That(withState, Is.EqualTo(new[]
            {
                Result<int, int>.Success(7),
                Result<int, int>.Failure(13),
                Result<int, int>.Failure(15),
            }));
        }

        [Test]
        public void EnsureSuccess_PlainAndState_ValidatesSuccessesAndPreservesExistingFailures()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).EnsureSuccess(x => x > 0, "err"));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().EnsureSuccess(null, "err"));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).EnsureSuccess(0, static (x, s) => x > s, "err"));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().EnsureSuccess<int, string, int>(0, null, "err"));

            using var subject = new Subject<Result<int, string>>();
            var plain = new List<Result<int, string>>();
            var withState = new List<Result<int, string>>();
            var calls = 0;

            using var d1 = subject.EnsureSuccess(x =>
            {
                calls++;
                return x >= 10;
            }, "too-small").Subscribe(plain.Add);
            using var d2 = subject.EnsureSuccess(10, static (x, min) => x >= min, "too-small").Subscribe(withState.Add);

            subject.OnNext(15);
            subject.OnNext(3);
            subject.OnNext("existing");

            Assert.That(calls, Is.EqualTo(2));
            var expected = new[]
            {
                Result<int, string>.Success(15),
                Result<int, string>.Failure("too-small"),
                Result<int, string>.Failure("existing"),
            };
            Assert.That(plain, Is.EqualTo(expected));
            Assert.That(withState, Is.EqualTo(expected));
        }

        [Test]
        public void SubscribeResult_PlainAndState_DispatchesSuccessFailureAndUnhandledErrors()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SubscribeResult(_ => { }, _ => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SubscribeResult(null, _ => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SubscribeResult(_ => { }, null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<Result<int, string>>)null).SubscribeResult(1, static (_, _) => { }, static (_, _) => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SubscribeResult<int, string, int>(1, null, static (_, _) => { }));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<Result<int, string>>().SubscribeResult<int, string, int>(1, static (_, _) => { }, null));

            var previousHandler = ObservableSystem.GetUnhandledExceptionHandler();
            var unhandled = new List<Exception>();
            ObservableSystem.RegisterUnhandledExceptionHandler(unhandled.Add);
            try
            {
                using var subject = new Subject<Result<int, string>>();
                var okList = new List<int>();
                var errList = new List<string>();
                var stateOk = new List<int>();
                var stateErr = new List<string>();

                var d1 = subject.SubscribeResult(
                    x =>
                    {
                        if (x == -1) throw new InvalidOperationException("in-ok");
                        okList.Add(x);
                    },
                    errList.Add);
                var d2 = subject.SubscribeResult(
                    (stateOk, stateErr),
                    static (x, s) => s.stateOk.Add(x),
                    static (e, s) => s.stateErr.Add(e));

                subject.OnNext(1);
                subject.OnNext("e1");
                subject.OnNext(-1);
                var resumeEx = new ArgumentException("resume");
                subject.OnErrorResume(resumeEx);
                var compEx = new FormatException("comp");
                subject.OnCompleted(global::R3.Result.Failure(compEx));

                d1.Dispose();
                d2.Dispose();

                Assert.That(okList, Is.EqualTo(new[] { 1 }));
                Assert.That(errList, Is.EqualTo(new[] { "e1" }));
                Assert.That(stateOk, Is.EqualTo(new[] { 1, -1 }));
                Assert.That(stateErr, Is.EqualTo(new[] { "e1" }));
                Assert.That(unhandled, Has.Some.Matches<Exception>(e => e.Message == "in-ok"));
                Assert.That(unhandled, Has.Some.SameAs(resumeEx));
                Assert.That(unhandled, Has.Some.SameAs(compEx));
            }
            finally
            {
                ObservableSystem.RegisterUnhandledExceptionHandler(previousHandler);
            }
        }

        [Test]
        public void ToResultObservable_PlainAndState_ConvertsOnErrorResumeToFailure_AndPreservesOnCompleted()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<int>)null).ToResultObservable(e => e.Message));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<int>().ToResultObservable<int, string>(null));
            Assert.Throws<ArgumentNullException>(() => ((Observable<int>)null).ToResultObservable("p:", static (e, p) => p + e.Message));
            Assert.Throws<ArgumentNullException>(() => Observable.Empty<int>().ToResultObservable<int, string, string>("p:", null));

            using var subject = new Subject<int>();
            var plain = new List<Result<int, string>>();
            var withState = new List<Result<int, string>>();
            var downstreamResume = new List<Exception>();
            global::R3.Result? completed = null;

            using var d1 = subject
                .ToResultObservable(ex =>
                {
                    if (ex is FormatException) throw new InvalidOperationException("mapper-boom");
                    return ex.Message;
                })
                .Subscribe(plain.Add, downstreamResume.Add, r => completed = r);
            using var d2 = subject
                .ToResultObservable("err:", static (ex, prefix) => prefix + ex.Message)
                .Subscribe(withState.Add, _ => { });

            subject.OnNext(1);
            subject.OnErrorResume(new ArgumentException("bad-arg"));
            subject.OnNext(2);
            subject.OnErrorResume(new FormatException("fmt"));
            var terminalEx = new NotSupportedException("terminal");
            subject.OnCompleted(global::R3.Result.Failure(terminalEx));

            Assert.That(plain, Is.EqualTo(new[]
            {
                Result<int, string>.Success(1),
                Result<int, string>.Failure("bad-arg"),
                Result<int, string>.Success(2),
            }));
            Assert.That(withState, Is.EqualTo(new[]
            {
                Result<int, string>.Success(1),
                Result<int, string>.Failure("err:bad-arg"),
                Result<int, string>.Success(2),
                Result<int, string>.Failure("err:fmt"),
            }));
            Assert.That(downstreamResume, Has.Count.EqualTo(1));
            Assert.That(downstreamResume[0].Message, Is.EqualTo("mapper-boom"));
            Assert.That(completed.HasValue && completed.Value.IsFailure, Is.True);
            Assert.That(completed.Value.Exception, Is.SameAs(terminalEx));
        }

        [Test]
        public void WhereHasValue_EmitsPresentValues_AndForwardsErrorsAndCompletion()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<Maybe<int>>)null).WhereHasValue());

            using var subject = new Subject<Maybe<int>>();
            var values = new List<int>();
            var resumed = new List<Exception>();
            global::R3.Result? completed = null;

            using (subject.WhereHasValue().Subscribe(values.Add, resumed.Add, r => completed = r))
            {
                subject.OnNext(Maybe<int>.From(10));
                subject.OnNext(Maybe<int>.None);
                subject.OnNext(Maybe<int>.From(20));
                var ex = new InvalidOperationException("resume");
                subject.OnErrorResume(ex);
                subject.OnCompleted();

                Assert.That(values, Is.EqualTo(new[] { 10, 20 }));
                Assert.That(resumed, Is.EqualTo(new[] { ex }));
                Assert.That(completed.HasValue && completed.Value.IsSuccess, Is.True);
            }
        }

        [Test]
        public void ToNopeResult_ConvertsSuccessFailureAndDefault()
        {
            Assert.That(global::R3.Result.Success.ToNopeResult(), Is.EqualTo(Result<Unit, Exception>.Success(Unit.Value)));
            Assert.That(default(global::R3.Result).ToNopeResult(), Is.EqualTo(Result<Unit, Exception>.Success(Unit.Value)));

            var ex = new InvalidOperationException("failed");
            var nopeFail = global::R3.Result.Failure(ex).ToNopeResult();
            Assert.That(nopeFail.IsFailure, Is.True);
            Assert.That(nopeFail.Error, Is.SameAs(ex));
        }

        [Test]
        public void EndToEnd_ResultPipeline_WorksWithoutUniTaskReferenceOrCollisions()
        {
            var r = Result<int, string>.Success(5);
            Assert.That(r.IsSuccess, Is.True);

            using var subject = new Subject<Result<int, string>>();
            var successes = new List<int>();
            var failures = new List<string>();

            using (subject
                .EnsureSuccess(0, static (x, min) => x > min, "non-positive")
                .SelectSuccess(2, static (x, mult) => x * mult)
                .BindSuccess(static x => x <= 20 ? Result<int, string>.Success(x) : Result<int, string>.Failure("overflow"))
                .DoFailure(failures, static (e, list) => list.Add("log:" + e))
                .SubscribeResult(
                    (successes, failures),
                    static (x, s) => s.successes.Add(x),
                    static (e, s) => s.failures.Add("sub:" + e)))
            {
                subject.OnNext(r);
                subject.OnNext(0);
                subject.OnNext(15);
                subject.OnNext("upstream");
            }

            Assert.That(successes, Is.EqualTo(new[] { 10 }));
            Assert.That(failures, Is.EqualTo(new[]
            {
                "log:non-positive", "sub:non-positive",
                "log:overflow", "sub:overflow",
                "log:upstream", "sub:upstream",
            }));
        }
    }
}
