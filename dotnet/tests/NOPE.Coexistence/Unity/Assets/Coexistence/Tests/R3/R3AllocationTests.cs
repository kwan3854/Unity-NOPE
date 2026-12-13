using System;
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
    /// Zero-allocation-per-element tests for <c>NOPE.R3</c> (#88). Verifies that every stream operator
    /// and conversion allocates 0 B per item after subscription (with static lambdas / state-passing
    /// overloads), on both .NET (net8.0/net9.0) and Unity Mono.
    /// </summary>
    [TestFixture]
    public sealed class R3AllocationTests
    {
        private static int _intSink;
        private static Result<int, int> _resultSink;
        private static Result<Unit, Exception> _nopeResultSink;
        private static global::R3.Result _r3ResultSink;
        private static Observable<int> _obsSink;

        [Test]
        public void Canary_DetectsAllocations()
        {
            R3AllocAssert.Allocates(() => _ = new object(), "new object()");
        }

        [Test]
        public void WhereSuccess_AndWhereFailure_AllocateZeroPerItem()
        {
            using var subject = new Subject<Result<int, int>>();
            using var okSub = subject.WhereSuccess().Subscribe(static x => _intSink = x);
            using var errSub = subject.WhereFailure().Subscribe(static e => _intSink = e);

            var ok = Result<int, int>.Success(42);
            var fail = Result<int, int>.Failure(7);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "WhereSuccess + WhereFailure (success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "WhereSuccess + WhereFailure (failure)");
        }

        [Test]
        public void WhereHasValue_AllocatesZeroPerItem()
        {
            using var subject = new Subject<Maybe<int>>();
            using var sub = subject.WhereHasValue().Subscribe(static x => _intSink = x);

            var some = Maybe<int>.From(42);
            var none = Maybe<int>.None;

            R3AllocAssert.Zero(() => subject.OnNext(some), "WhereHasValue (Some)");
            R3AllocAssert.Zero(() => subject.OnNext(none), "WhereHasValue (None)");
        }

        [Test]
        public void SelectSuccess_PlainAndState_AllocateZeroPerItem()
        {
            using var subject = new Subject<Result<int, int>>();
            using var sub = subject
                .SelectSuccess(static x => x + 1)
                .SelectSuccess(3, static (x, mult) => x * mult)
                .Subscribe(static r => _resultSink = r);

            var ok = Result<int, int>.Success(5);
            var fail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "SelectSuccess + SelectSuccess(state) (success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "SelectSuccess + SelectSuccess(state) (failure)");
        }

        [Test]
        public void BindSuccess_PlainAndState_AllocateZeroPerItem()
        {
            using var subject = new Subject<Result<int, int>>();
            using var sub = subject
                .BindSuccess(static x => Result<int, int>.Success(x + 1))
                .BindSuccess(2, static (x, mult) => Result<int, int>.Success(x * mult))
                .Subscribe(static r => _resultSink = r);

            var ok = Result<int, int>.Success(5);
            var fail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "BindSuccess + BindSuccess(state) (success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "BindSuccess + BindSuccess(state) (failure)");
        }

        [Test]
        public void BindAwait_PlainAndState_AllocateZeroPerItem_WhenSyncOrFailed()
        {
            using var subject = new Subject<Result<int, int>>();
            using var sub = subject
                .BindAwait(static (x, _) => new ValueTask<Result<int, int>>(Result<int, int>.Success(x + 1)))
                .BindAwait(2, static (x, mult, _) => new ValueTask<Result<int, int>>(Result<int, int>.Success(x * mult)))
                .Subscribe(static r => _resultSink = r);

            var ok = Result<int, int>.Success(5);
            var fail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "BindAwait + BindAwait(state) (sync ValueTask success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "BindAwait + BindAwait(state) (failure short-circuit)");
        }

        [Test]
        public void DoSuccessAndDoFailure_PlainAndState_AllocateZeroPerItem()
        {
            var box = new Counter();
            using var subject = new Subject<Result<int, int>>();
            using var sub = subject
                .DoSuccess(static x => _intSink = x)
                .DoSuccess(box, static (x, c) => c.Value = x)
                .DoFailure(static e => _intSink = e)
                .DoFailure(box, static (e, c) => c.Value = e)
                .Subscribe(static r => _resultSink = r);

            var ok = Result<int, int>.Success(5);
            var fail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "DoSuccess + DoFailure (success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "DoSuccess + DoFailure (failure)");
        }

        [Test]
        public void SelectFailureAndEnsureSuccess_PlainAndState_AllocateZeroPerItem()
        {
            using var subject = new Subject<Result<int, int>>();
            using var sub = subject
                .EnsureSuccess(static x => x > 0, -1)
                .EnsureSuccess(100, static (x, max) => x <= max, -2)
                .SelectFailure(static e => e * 2)
                .SelectFailure(1, static (e, add) => e - add)
                .Subscribe(static r => _resultSink = r);

            var ok = Result<int, int>.Success(5);
            var failPredicate = Result<int, int>.Success(200);
            var existingFail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "EnsureSuccess + SelectFailure (success)");
            R3AllocAssert.Zero(() => subject.OnNext(failPredicate), "EnsureSuccess + SelectFailure (predicate failure)");
            R3AllocAssert.Zero(() => subject.OnNext(existingFail), "EnsureSuccess + SelectFailure (existing failure)");
        }

        [Test]
        public void SubscribeResult_PlainAndState_AllocateZeroPerItem()
        {
            var box = new Counter();
            using var subject = new Subject<Result<int, int>>();
            using var s1 = subject.SubscribeResult(static x => _intSink = x, static e => _intSink = e);
            using var s2 = subject.SubscribeResult(box, static (x, c) => c.Value = x, static (e, c) => c.Value = e);

            var ok = Result<int, int>.Success(5);
            var fail = Result<int, int>.Failure(9);

            R3AllocAssert.Zero(() => subject.OnNext(ok), "SubscribeResult plain + state (success)");
            R3AllocAssert.Zero(() => subject.OnNext(fail), "SubscribeResult plain + state (failure)");
        }

        [Test]
        public void ToResultObservable_PlainAndState_AllocateZeroPerItemAndError()
        {
            using var subject = new Subject<int>();
            using var s1 = subject.ToResultObservable(static _ => 1).Subscribe(static r => _resultSink = r);
            using var s2 = subject.ToResultObservable(2, static (_, code) => code).Subscribe(static r => _resultSink = r);

            var error = new InvalidOperationException("reused");

            R3AllocAssert.Zero(() => subject.OnNext(42), "ToResultObservable (OnNext)");
            R3AllocAssert.Zero(() => subject.OnErrorResume(error), "ToResultObservable (OnErrorResume)");
        }

        [Test]
        public void FullChainedPipeline_AllocatesZeroPerItem()
        {
            var box = new Counter();
            using var subject = new Subject<int>();
            using var sub = subject
                .ToResultObservable(99, static (_, code) => code)
                .EnsureSuccess(0, static (x, min) => x > min, -1)
                .SelectSuccess(10, static (x, mult) => x * mult)
                .BindSuccess(1000, static (x, cap) => x <= cap ? Result<int, int>.Success(x) : Result<int, int>.Failure(-2))
                .DoSuccess(box, static (x, c) => c.Value = x)
                .DoFailure(box, static (e, c) => c.Value = e)
                .SubscribeResult(box, static (x, c) => c.Value += x, static (e, c) => c.Value -= e);

            var error = new InvalidOperationException("reused");

            R3AllocAssert.Zero(() => subject.OnNext(5), "Chained R3 Result pipeline (success)");
            R3AllocAssert.Zero(() => subject.OnNext(-3), "Chained R3 Result pipeline (predicate failure)");
            R3AllocAssert.Zero(() => subject.OnErrorResume(error), "Chained R3 Result pipeline (OnErrorResume failure)");
        }

        [Test]
        public void ConversionsAndNoneToObservable_AllocateZeroPerCall()
        {
            var r3Ok = global::R3.Result.Success;
            var r3Fail = global::R3.Result.Failure(new InvalidOperationException("err"));
            var nopeOk = Result<Unit, Exception>.Success(Unit.Value);
            var nopeFail = Result<Unit, Exception>.Failure(new InvalidOperationException("err"));
            var none = Maybe<int>.None;

            R3AllocAssert.Zero(() => _nopeResultSink = r3Ok.ToNopeResult(), "R3.Result.Success.ToNopeResult");
            R3AllocAssert.Zero(() => _nopeResultSink = r3Fail.ToNopeResult(), "R3.Result.Failure.ToNopeResult");
            R3AllocAssert.Zero(() => _r3ResultSink = nopeOk.ToR3Result(), "Result.Success.ToR3Result");
            R3AllocAssert.Zero(() => _r3ResultSink = nopeFail.ToR3Result(), "Result.Failure.ToR3Result");
            R3AllocAssert.Zero(() => _obsSink = none.ToObservable(), "Maybe<T>.None.ToObservable");
        }

        private sealed class Counter
        {
            public int Value;
        }
    }
}
