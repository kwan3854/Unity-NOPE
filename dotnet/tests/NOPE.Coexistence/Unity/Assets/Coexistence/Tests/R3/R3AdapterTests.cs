using System;
using System.Collections.Generic;
using System.Threading;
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
        public void BindAwait_PlainAndState_BypassesFailuresAndSupportsAwaitOperationSwitch()
        {
            Assert.Throws<ArgumentNullException>(() =>
                ((Observable<Result<int, string>>)null).BindAwait((x, ct) => new ValueTask<Result<int, string>>(x)));
            Assert.Throws<ArgumentNullException>(() =>
                Observable.Empty<Result<int, string>>().BindAwait<int, int, string>(null));
            Assert.Throws<ArgumentNullException>(() =>
                ((Observable<Result<int, string>>)null).BindAwait(1, static (x, s, ct) => new ValueTask<Result<int, string>>(x + s)));
            Assert.Throws<ArgumentNullException>(() =>
                Observable.Empty<Result<int, string>>().BindAwait<int, int, string, int>(1, null));
            Assert.Throws<ArgumentNullException>(() =>
                Observable.Empty<Result<int, string>>().BindAwait<int, int, string, int>(1, null, AwaitOperation.Switch));

            // Synchronous ValueTask completion + failure bypass.
            using var syncSubject = new Subject<Result<int, string>>();
            var syncItems = new List<Result<int, string>>();
            var stateItems = new List<Result<int, string>>();
            var binderCalls = 0;

            using var ds1 = syncSubject.BindAwait((x, _) =>
            {
                binderCalls++;
                return new ValueTask<Result<int, string>>(x > 0 ? Result<int, string>.Success(x * 3) : Result<int, string>.Failure("neg"));
            }).Subscribe(syncItems.Add);

            using var ds2 = syncSubject.BindAwait(7, static (x, add, _) =>
                new ValueTask<Result<int, string>>(Result<int, string>.Success(x + add)))
                .Subscribe(stateItems.Add);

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
            Assert.That(stateItems, Is.EqualTo(new[]
            {
                Result<int, string>.Success(9),
                Result<int, string>.Failure("upstream-err"),
                Result<int, string>.Success(3),
            }));

            // Pending async step with AwaitOperation.Switch cancels the first in-flight token.
            using var switchSubject = new Subject<Result<int, string>>();
            var firstTcs = new TaskCompletionSource<Result<int, string>>();
            var secondTcs = new TaskCompletionSource<Result<int, string>>();
            var firstCanceled = false;
            var emitted = new List<Result<int, string>>();

            using (switchSubject.BindAwait(
                (firstTcs, secondTcs),
                (x, state, ct) =>
                {
                    if (x == 1)
                    {
                        ct.Register(() =>
                        {
                            firstCanceled = true;
                            state.firstTcs.TrySetCanceled(ct);
                        });
                        return new ValueTask<Result<int, string>>(state.firstTcs.Task);
                    }

                    return new ValueTask<Result<int, string>>(state.secondTcs.Task);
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
        public void Maybe_WhereHasValue_AndToObservable_BridgeBothWays()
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

            // Maybe<T>.ToObservable: Some emits once and completes; None completes empty; both replay per subscription.
            var someStream = Maybe<int>.From(42).ToObservable();
            var some1 = new List<int>();
            var some2 = new List<int>();
            var someCompleted = false;
            using (someStream.Subscribe(some1.Add, _ => someCompleted = true)) { }
            using (someStream.Subscribe(some2.Add)) { }
            Assert.That(some1, Is.EqualTo(new[] { 42 }));
            Assert.That(some2, Is.EqualTo(new[] { 42 }));
            Assert.That(someCompleted, Is.True);

            var noneStream = Maybe<int>.None.ToObservable();
            var noneItems = new List<int>();
            var noneCompleted = false;
            using (noneStream.Subscribe(noneItems.Add, r => noneCompleted = r.IsSuccess)) { }
            Assert.That(noneItems, Is.Empty);
            Assert.That(noneCompleted, Is.True);
        }

        [Test]
        public void TryFirstAsync_HandlesSyncPendingEmptyNullFailureAndCancellation()
        {
            Assert.Throws<ArgumentNullException>(() => ((Observable<int>)null).TryFirstAsync());

            // Sync Return / Empty / null reference value.
            var syncSome = Observable.Return(99).TryFirstAsync();
            Assert.That(syncSome.IsCompletedSuccessfully, Is.True);
            Assert.That(syncSome.Result, Is.EqualTo(Maybe<int>.From(99)));

            var syncNone = Observable.Empty<int>().TryFirstAsync();
            Assert.That(syncNone.IsCompletedSuccessfully, Is.True);
            Assert.That(syncNone.Result, Is.EqualTo(Maybe<int>.None));

            var syncNull = Observable.Return<string>(null).TryFirstAsync();
            Assert.That(syncNull.IsCompletedSuccessfully, Is.True);
            Assert.That(syncNull.Result, Is.EqualTo(Maybe<string>.None));

            // Sync terminal failure.
            var syncErr = new InvalidOperationException("sync-fail");
            var syncFailTask = Observable.Throw<int>(syncErr).TryFirstAsync();
            Assert.That(syncFailTask.IsFaulted, Is.True);
            Assert.That(Assert.Throws<InvalidOperationException>(() => syncFailTask.GetAwaiter().GetResult()), Is.SameAs(syncErr));

            // Pre-canceled token does not subscribe.
            var subscribed = false;
            var guarded = Observable.Create<int>(_ =>
            {
                subscribed = true;
                return Disposable.Empty;
            });
            using var preCts = new CancellationTokenSource();
            preCts.Cancel();
            var preCanceledTask = guarded.TryFirstAsync(preCts.Token);
            Assert.That(preCanceledTask.IsCanceled, Is.True);
            Assert.That(subscribed, Is.False);

            // Pending Subject: resolves on first item and immediately unsubscribes.
            var upstreamDisposed = false;
            using var subject = new Subject<int>();
            var tracked = Observable.Create<int>(obs =>
            {
                var d = subject.Subscribe(obs);
                return Disposable.Create(() =>
                {
                    upstreamDisposed = true;
                    d.Dispose();
                });
            });
            var pending = tracked.TryFirstAsync();
            Assert.That(pending.IsCompleted, Is.False);
            subject.OnNext(7);
            subject.OnNext(8);
            Assert.That(upstreamDisposed, Is.True);
            Assert.That(pending.AsTask().GetAwaiter().GetResult(), Is.EqualTo(Maybe<int>.From(7)));

            // Pending Subject completing empty -> None.
            using var emptySubject = new Subject<int>();
            var pendingEmpty = emptySubject.TryFirstAsync();
            emptySubject.OnCompleted();
            Assert.That(pendingEmpty.AsTask().GetAwaiter().GetResult(), Is.EqualTo(Maybe<int>.None));

            // Pending Subject completing with failure -> throws original exception.
            using var failSubject = new Subject<int>();
            var pendingFail = failSubject.TryFirstAsync();
            var asyncErr = new FormatException("async-fail");
            failSubject.OnCompleted(global::R3.Result.Failure(asyncErr));
            Assert.That(Assert.Throws<FormatException>(() => pendingFail.AsTask().GetAwaiter().GetResult()), Is.SameAs(asyncErr));

            // Pending Subject canceled mid-flight -> cancels task and disposes upstream.
            var cancelDisposed = false;
            using var cancelSubject = new Subject<int>();
            var cancelTracked = Observable.Create<int>(obs =>
            {
                var d = cancelSubject.Subscribe(obs);
                return Disposable.Create(() =>
                {
                    cancelDisposed = true;
                    d.Dispose();
                });
            });
            using var midCts = new CancellationTokenSource();
            var pendingCancel = cancelTracked.TryFirstAsync(midCts.Token);
            midCts.Cancel();
            Assert.That(cancelDisposed, Is.True);
            Assert.Throws<TaskCanceledException>(() => pendingCancel.AsTask().GetAwaiter().GetResult());

            // OnErrorResume is forwarded to UnhandledExceptionHandler without completing TryFirstAsync.
            var previousHandler = ObservableSystem.GetUnhandledExceptionHandler();
            var unhandled = new List<Exception>();
            ObservableSystem.RegisterUnhandledExceptionHandler(unhandled.Add);
            try
            {
                using var resumeSubject = new Subject<int>();
                var waitTask = resumeSubject.TryFirstAsync();
                var resumeErr = new ArgumentException("non-terminal");
                resumeSubject.OnErrorResume(resumeErr);
                Assert.That(waitTask.IsCompleted, Is.False);
                Assert.That(unhandled, Is.EqualTo(new[] { resumeErr }));
                resumeSubject.OnNext(55);
                Assert.That(waitTask.AsTask().GetAwaiter().GetResult(), Is.EqualTo(Maybe<int>.From(55)));
            }
            finally
            {
                ObservableSystem.RegisterUnhandledExceptionHandler(previousHandler);
            }
        }

        [Test]
        public void R3ResultConversions_RoundTripSuccessFailureAndDefault()
        {
            Assert.That(global::R3.Result.Success.ToNopeResult(), Is.EqualTo(Result<Unit, Exception>.Success(Unit.Value)));
            Assert.That(default(global::R3.Result).ToNopeResult(), Is.EqualTo(Result<Unit, Exception>.Success(Unit.Value)));

            var ex = new InvalidOperationException("failed");
            var nopeFail = global::R3.Result.Failure(ex).ToNopeResult();
            Assert.That(nopeFail.IsFailure, Is.True);
            Assert.That(nopeFail.Error, Is.SameAs(ex));

            var backOk = Result<Unit, Exception>.Success(Unit.Value).ToR3Result();
            Assert.That(backOk.IsSuccess, Is.True);

            var backGenericOk = Result<int, Exception>.Success(123).ToR3Result();
            Assert.That(backGenericOk.IsSuccess, Is.True);

            var backFail = nopeFail.ToR3Result();
            Assert.That(backFail.IsFailure, Is.True);
            Assert.That(backFail.Exception, Is.SameAs(ex));

            Assert.Throws<ArgumentNullException>(() => Result<int, Exception>.Failure(null).ToR3Result());
        }

        [Test]
        public void NopeObservable_FromAsync_HandlesSyncPendingThrowsErrorsAndCancellation()
        {
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromAsync<int, string>(null, e => e.Message));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromAsync<int, string>(_ => new ValueTask<int>(1), null));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromAsync<int, string, int>(1, null, e => e.Message));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromAsync<int, string, int>(1, static (s, _) => new ValueTask<int>(s), null));

            // Cold + sync success.
            var invocations = 0;
            var cold = NopeObservable.FromAsync(_ => new ValueTask<int>(++invocations), e => e.Message);
            var first = new List<Result<int, string>>();
            var second = new List<Result<int, string>>();
            var completed = false;
            using (cold.Subscribe(first.Add, r => completed = r.IsSuccess)) { }
            using (cold.Subscribe(second.Add)) { }
            Assert.That(first, Is.EqualTo(new[] { Result<int, string>.Success(1) }));
            Assert.That(second, Is.EqualTo(new[] { Result<int, string>.Success(2) }));
            Assert.That(completed, Is.True);

            // State-passing overload.
            var stateItems = new List<Result<int, string>>();
            using (NopeObservable.FromAsync(42, static (s, _) => new ValueTask<int>(s), static e => e.Message).Subscribe(stateItems.Add)) { }
            Assert.That(stateItems, Is.EqualTo(new[] { Result<int, string>.Success(42) }));

            // Direct synchronous throw -> Failure(mapped) + Success completion.
            var syncThrowItems = new List<Result<int, string>>();
            global::R3.Result? syncThrowCompleted = null;
            using (NopeObservable.FromAsync<int, string>(
                _ => throw new InvalidOperationException("direct"),
                e => "mapped:" + e.Message).Subscribe(syncThrowItems.Add, r => syncThrowCompleted = r)) { }
            Assert.That(syncThrowItems, Is.EqualTo(new[] { Result<int, string>.Failure("mapped:direct") }));
            Assert.That(syncThrowCompleted.HasValue && syncThrowCompleted.Value.IsSuccess, Is.True);

            // Faulted ValueTask (sync) -> Failure(mapped).
            var faultedItems = new List<Result<int, string>>();
            using (NopeObservable.FromAsync(
                _ => new ValueTask<int>(Task.FromException<int>(new ArgumentException("faulted"))),
                e => e.Message).Subscribe(faultedItems.Add)) { }
            Assert.That(faultedItems, Is.EqualTo(new[] { Result<int, string>.Failure("faulted") }));

            // Pending TCS -> success and failure.
            var okTcs = new TaskCompletionSource<int>();
            var pendingOk = new List<Result<int, string>>();
            global::R3.Result? pendingOkComp = null;
            using (NopeObservable.FromAsync(_ => new ValueTask<int>(okTcs.Task), e => e.Message)
                .Subscribe(pendingOk.Add, r => pendingOkComp = r))
            {
                Assert.That(pendingOk, Is.Empty);
                okTcs.SetResult(77);
                Assert.That(pendingOk, Is.EqualTo(new[] { Result<int, string>.Success(77) }));
                Assert.That(pendingOkComp.HasValue && pendingOkComp.Value.IsSuccess, Is.True);
            }

            var errTcs = new TaskCompletionSource<int>();
            var pendingErr = new List<Result<int, string>>();
            global::R3.Result? pendingErrComp = null;
            using (NopeObservable.FromAsync(_ => new ValueTask<int>(errTcs.Task), e => "e:" + e.Message)
                .Subscribe(pendingErr.Add, r => pendingErrComp = r))
            {
                errTcs.SetException(new InvalidOperationException("async-boom"));
                Assert.That(pendingErr, Is.EqualTo(new[] { Result<int, string>.Failure("e:async-boom") }));
                Assert.That(pendingErrComp.HasValue && pendingErrComp.Value.IsSuccess, Is.True);
            }

            // Dispose cancels token and suppresses errorFactory + emissions.
            var disposeTcs = new TaskCompletionSource<int>();
            var tokenCanceled = false;
            var errorFactoryCalled = false;
            var afterDispose = new List<Result<int, string>>();
            var sub = NopeObservable.FromAsync(
                ct =>
                {
                    ct.Register(() =>
                    {
                        tokenCanceled = true;
                        disposeTcs.TrySetCanceled(ct);
                    });
                    return new ValueTask<int>(disposeTcs.Task);
                },
                e =>
                {
                    errorFactoryCalled = true;
                    return e.Message;
                }).Subscribe(afterDispose.Add);
            sub.Dispose();
            Assert.That(tokenCanceled, Is.True);
            Assert.That(errorFactoryCalled, Is.False);
            Assert.That(afterDispose, Is.Empty);

            // External OperationCanceledException is NOT mapped to E; completes with R3.Result.Failure(oce).
            var extOce = new OperationCanceledException("external");
            var extErrorCalled = false;
            var extItems = new List<Result<int, string>>();
            global::R3.Result? extCompleted = null;
            using (NopeObservable.FromAsync<int, string>(
                _ => throw extOce,
                e =>
                {
                    extErrorCalled = true;
                    return e.Message;
                }).Subscribe(extItems.Add, r => extCompleted = r)) { }
            Assert.That(extErrorCalled, Is.False);
            Assert.That(extItems, Is.Empty);
            Assert.That(extCompleted.HasValue && extCompleted.Value.IsFailure, Is.True);
            Assert.That(extCompleted.Value.Exception, Is.SameAs(extOce));

            // errorFactory throwing terminates with R3.Result.Failure(factoryError).
            var mapperErr = new FormatException("bad-mapper");
            global::R3.Result? mapperCompleted = null;
            using (NopeObservable.FromAsync<int, string>(
                _ => throw new InvalidOperationException("orig"),
                _ => throw mapperErr).Subscribe(_ => { }, r => mapperCompleted = r)) { }
            Assert.That(mapperCompleted.HasValue && mapperCompleted.Value.IsFailure, Is.True);
            Assert.That(mapperCompleted.Value.Exception, Is.SameAs(mapperErr));
        }

        [Test]
        public void NopeObservable_FromResultAsync_EmitsResultsMapsUnexpectedExceptionsAndPreservesCancellation()
        {
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromResultAsync<int, string>(null, e => e.Message));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromResultAsync<int, string>(_ => new ValueTask<Result<int, string>>(1), null));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromResultAsync<int, string, int>(1, null, e => e.Message));
            Assert.Throws<ArgumentNullException>(() => NopeObservable.FromResultAsync<int, string, int>(1, static (s, _) => new ValueTask<Result<int, string>>(s), null));

            // Sync success & domain failure pass through untouched.
            var okOut = new List<Result<int, string>>();
            using (NopeObservable.FromResultAsync(_ => new ValueTask<Result<int, string>>(Result<int, string>.Success(5)), e => e.Message).Subscribe(okOut.Add)) { }
            Assert.That(okOut, Is.EqualTo(new[] { Result<int, string>.Success(5) }));

            var failOut = new List<Result<int, string>>();
            using (NopeObservable.FromResultAsync("domain-err", static (err, _) => new ValueTask<Result<int, string>>(Result<int, string>.Failure(err)), static e => e.Message).Subscribe(failOut.Add)) { }
            Assert.That(failOut, Is.EqualTo(new[] { Result<int, string>.Failure("domain-err") }));

            // Pending Result + unexpected exception mapping.
            var tcs = new TaskCompletionSource<Result<int, string>>();
            var pendingOut = new List<Result<int, string>>();
            global::R3.Result? pendingComp = null;
            using (NopeObservable.FromResultAsync(_ => new ValueTask<Result<int, string>>(tcs.Task), e => "ex:" + e.Message)
                .Subscribe(pendingOut.Add, r => pendingComp = r))
            {
                tcs.SetException(new InvalidOperationException("kaboom"));
                Assert.That(pendingOut, Is.EqualTo(new[] { Result<int, string>.Failure("ex:kaboom") }));
                Assert.That(pendingComp.HasValue && pendingComp.Value.IsSuccess, Is.True);
            }

            // Pending external cancellation preserves OperationCanceledException.
            var cancelTcs = new TaskCompletionSource<Result<int, string>>();
            var extErrorCalled = false;
            global::R3.Result? cancelComp = null;
            using var extCts = new CancellationTokenSource();
            using (NopeObservable.FromResultAsync(
                _ => new ValueTask<Result<int, string>>(cancelTcs.Task),
                e =>
                {
                    extErrorCalled = true;
                    return e.Message;
                }).Subscribe(_ => { }, r => cancelComp = r))
            {
                extCts.Cancel();
                Assert.That(cancelTcs.TrySetCanceled(extCts.Token), Is.True);
                Assert.That(extErrorCalled, Is.False);
                Assert.That(cancelComp.HasValue && cancelComp.Value.IsFailure, Is.True);
                Assert.That(cancelComp.Value.Exception, Is.InstanceOf<OperationCanceledException>());
            }

            // Subscription disposal cancels the factory token and emits nothing.
            var disposeTcs = new TaskCompletionSource<Result<int, string>>();
            var disposedTokenCanceled = false;
            var emitted = new List<Result<int, string>>();
            var sub = NopeObservable.FromResultAsync(
                disposeTcs,
                (state, ct) =>
                {
                    ct.Register(() =>
                    {
                        disposedTokenCanceled = true;
                        state.TrySetCanceled(ct);
                    });
                    return new ValueTask<Result<int, string>>(state.Task);
                },
                static e => e.Message).Subscribe(emitted.Add);
            sub.Dispose();
            Assert.That(disposedTokenCanceled, Is.True);
            Assert.That(emitted, Is.Empty);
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
