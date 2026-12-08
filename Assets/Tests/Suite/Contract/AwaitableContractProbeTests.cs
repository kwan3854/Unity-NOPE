// Generated from UniTaskContractProbeTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using System;
using System.Collections.Generic;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Contract
{
    /// <summary>
    /// Probes of the asynchronous rules A1 to A6 of docs/testing/behavior-contract.md that hold in both
    /// flavors. The Awaitable twin is generated from this file (dotnet/tools/FlavorTwins).
    /// </summary>
    public sealed class AwaitableContractProbeTests
    {
        private static readonly System.Threading.CancellationToken SourceToken = CancelTokens.Create("probe source token");

        [Test]
        public void SafeFamily_Awaitable_CanceledOrFaultedReceiver_PropagatesWithoutCallingTheHandler()
        {
            var handled = 0;
            Func<Exception, string> handler = e =>
            {
                handled++;
                return "h";
            };

            var mapSafe = AwaitableProbe.Observe(() => ManualAwaitable<Result<int, string>>.Canceled(SourceToken).MapSafe(x => x + 1, handler));
            Expect.Equal(mapSafe.Outcome, Outcome<Result<int, string>>.Canceled(SourceToken));
            var tapSafe = AwaitableProbe.Observe(() => ManualAwaitable<Result<int, string>>.Canceled(SourceToken).TapSafe(x => { }, handler));
            Expect.Equal(tapSafe.Outcome, Outcome<Result<int, string>>.Canceled(SourceToken));

            var boom = new InvalidOperationException("source");
            var bindSafe = AwaitableProbe.Observe(() => ManualAwaitable<Result<int, string>>.Faulted(boom).BindSafe(x => Result<int, string>.Success(x), handler));
            Expect.Equal(bindSafe.Outcome, Outcome<Result<int, string>>.Faulted(boom));
            Assert.That(handled, Is.EqualTo(0), "the handler only sees exceptions of the callback");
        }

        [Test]
        public void Callback_Awaitable_SyncThrowOrNull_BecomesAFaultedTask_NotASynchronousThrow()
        {
            var boom = new InvalidOperationException("boom");
            Func<int, Awaitable<int>> throwing = x => throw boom;
            Func<int, Awaitable<int>> nullSelector = null;

            Expect.Equal(
                AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom));
            var nul = AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(nullSelector)).Outcome;
            Assert.That(nul.Kind, Is.EqualTo(OutcomeKind.Faulted), "null callback: NullReferenceException through the task");
            Assert.That(nul.Exception, Is.TypeOf<NullReferenceException>());
            Assert.That(
                AwaitableProbe.Observe(() => Result.SuccessIf((Func<Awaitable<bool>>)null, 1, "e")).Outcome.Kind,
                Is.EqualTo(OutcomeKind.Faulted));
        }

        [Test]
        public void Bind_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var a = AwaitableProbe.Observe(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(1))
                .Bind(x => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(x + 1))));
            Assert.That(a.CompletedSynchronously, Is.True);
            Expect.Equal(a.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(2)));

            var failure = AwaitableProbe.Observe(() => Result<int, string>.Failure("e").Map(x => ManualAwaitable<int>.Completed(x)));
            Assert.That(failure.CompletedSynchronously, Is.True);
            Expect.Equal(failure.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("e")));
        }

        [Test]
        public void Or_Awaitable_FailureReceiver_AwaitsTheFallbackTask()
        {
            var fallback = new ManualAwaitable<Result<int, string>>();
            var probe = AwaitableProbe.Observe(() => Result<int, string>.Failure("e").Or(fallback.Task));
            Assert.That(probe.IsPending, Is.True, "completed before the fallback task");
            fallback.SetResult(Result<int, string>.Failure("e2"));
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("e2")));
        }

        [Test]
        public void Combine_Awaitable_AwaitsInArgumentOrder_NotInCompletionOrder()
        {
            var first = new ManualAwaitable<Result<int, string>>();
            var second = new ManualAwaitable<Result<int, string>>();
            var probe = AwaitableProbe.Observe(() => Result.Combine(first.Task, second.Task));

            second.SetResult(Result<int, string>.Failure("second"));
            Assert.That(probe.IsPending, Is.True, "Combine awaits in argument order, not completion order");
            first.SetResult(Result<int, string>.Failure("first"));
            Expect.Equal(probe.Outcome, Outcome<Result<Unit, string>>.OfValue(Result<Unit, string>.Failure("first")));
        }

        [Test]
        public void CombineValues_Awaitable_EmptyArrayIsASuccess_NullArrayFaults()
        {
            var empty = AwaitableProbe.Observe(() => Result.CombineValues(new Awaitable<Result<int, string>>[0]));
            Assert.That(empty.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(empty.Outcome.Value.Value, Is.Empty);

            Awaitable<Result<int, string>>[] nullArray = null;
            var nul = AwaitableProbe.Observe(() => Result.CombineValues(nullArray));
            Assert.That(nul.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(nul.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        [Test]
        public void TryFirst_Awaitable_AsyncPredicate_AwaitsOneItemAtATime_AndStopsAtTheFirstMatch()
        {
            var trace = new Trace();
            var gates = new List<ManualAwaitable<bool>>();
            var probe = AwaitableProbe.Observe(() => new[] { 1, 2, 3 }.TryFirst(x =>
            {
                trace.Add("predicate", x);
                var gate = new ManualAwaitable<bool>();
                gates.Add(gate);
                return gate.Task;
            }));

            Assert.That(trace.ToString(), Is.EqualTo("[predicate(1)]"), "one item at a time");
            gates[0].SetResult(false);
            Assert.That(trace.ToString(), Is.EqualTo("[predicate(1), predicate(2)]"));
            gates[1].SetResult(true);
            Expect.Equal(probe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(2)));
            Assert.That(trace.Count, Is.EqualTo(2), "the third item is never tested");
        }
    }
}
#endif
