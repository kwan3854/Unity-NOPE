using System;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_AWAITABLE
using UnityEngine;
#endif
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Match: exactly one of the two callbacks runs, once, with the payload of its state, and
    /// Match returns what it returns (behavior-contract.md, section 4). Rules S1 to S4 (section 3) apply
    /// to each callback on its own path.
    /// </summary>
    public sealed class MatchTests
    {
        private static Func<int, string> OnSuccess(Trace trace) => x =>
        {
            trace.Add("onSuccess", x);
            return "ok:" + x;
        };

        private static Func<string, string> OnFailure(Trace trace) => e =>
        {
            trace.Add("onFailure", e);
            return "failed:" + e;
        };

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Match_S2_OnSuccess_RunsOnlyOnSuccess_OnceWithTheValue_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Ok.Match(OnSuccess(trace), OnFailure(trace));

            Assert.That(result, Is.EqualTo("ok:3"));
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3)]"));
        }

        [Test]
        public void Match_S2_OnFailure_RunsOnlyOnFailure_OnceWithTheError_AndReturnsWhatItReturns()
        {
            var trace = new Trace();

            var result = Err.Match(OnSuccess(trace), OnFailure(trace));

            Assert.That(result, Is.EqualTo("failed:e1"));
            Assert.That(trace.ToString(), Is.EqualTo("[onFailure(\"e1\")]"));
        }

        [Test]
        public void Match_S4_AnExceptionFromEitherCallback_PassesThroughAsTheSameInstance()
        {
            var trace = new Trace();
            var boomSuccess = new InvalidOperationException("onSuccess");
            var boomFailure = new ArgumentException("onFailure");
            Func<int, string> onSuccess = x =>
            {
                trace.Add("onSuccess", x);
                throw boomSuccess;
            };
            Func<string, string> onFailure = e =>
            {
                trace.Add("onFailure", e);
                throw boomFailure;
            };

            Expect.Equal(Run(() => Ok.Match(onSuccess, onFailure)), Outcome<string>.Threw(boomSuccess), "on success");
            Expect.Equal(Run(() => Err.Match(onSuccess, onFailure)), Outcome<string>.Threw(boomFailure), "on failure");
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3), onFailure(\"e1\")]"));
        }

        [Test]
        public void Match_S1_NullCallback_ThrowsNullReferenceOnlyOnItsOwnPath()
        {
            var trace = new Trace();
            Func<int, string> nullOnSuccess = null;
            Func<string, string> nullOnFailure = null;

            var successWithNullOnSuccess = Run(() => Ok.Match(nullOnSuccess, OnFailure(trace)));
            var failureWithNullOnFailure = Run(() => Err.Match(OnSuccess(trace), nullOnFailure));

            Assert.That(successWithNullOnSuccess.Kind, Is.EqualTo(OutcomeKind.Threw), "null onSuccess on a success");
            Assert.That(successWithNullOnSuccess.Exception, Is.TypeOf<NullReferenceException>(), "null onSuccess on a success");
            Assert.That(failureWithNullOnFailure.Kind, Is.EqualTo(OutcomeKind.Threw), "null onFailure on a failure");
            Assert.That(failureWithNullOnFailure.Exception, Is.TypeOf<NullReferenceException>(), "null onFailure on a failure");
            Assert.That(trace.Count, Is.EqualTo(0), "the other callback ran");

            Assert.That(Ok.Match(OnSuccess(trace), nullOnFailure), Is.EqualTo("ok:3"), "null onFailure on a success");
            Assert.That(Err.Match(nullOnSuccess, OnFailure(trace)), Is.EqualTo("failed:e1"), "null onSuccess on a failure");
            Assert.That(trace.ToString(), Is.EqualTo("[onSuccess(3), onFailure(\"e1\")]"));
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        private static UniTask<Result<int, string>> Completed(Result<int, string> receiver) => ManualUniTask<Result<int, string>>.Completed(receiver);

        private static UniTask<string> Completed(string value) => ManualUniTask<string>.Completed(value);

        [Test]
        public void Match_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Binary<Result<int, string>, int, string, string>(
                "Result.Match", AsyncReceivers, x => "ok:" + x, e => "failed:" + e,
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f));
        }

        [Test]
        public void Match_UniTask_TheTaskOfTheBranchThatDoesNotRun_IsNeverCreated()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var successCalls = 0;
                var failureCalls = 0;
                Func<int, string> onSuccess = x =>
                {
                    successCalls++;
                    return "ok:" + x;
                };
                Func<string, string> onFailure = e =>
                {
                    failureCalls++;
                    return "failed:" + e;
                };
                Func<int, UniTask<string>> onSuccessAsync = x => Completed(onSuccess(x));
                Func<string, UniTask<string>> onFailureAsync = e => Completed(onFailure(e));
                var expected = receiver.IsSuccess ? "ok:" + Value : "failed:" + Error;

                void OnlyItsBranchRan(string overload, Func<UniTask<string>> call)
                {
                    successCalls = 0;
                    failureCalls = 0;
                    var text = overload + ", receiver " + Describe.Value(receiver);

                    Expect.Equal(UniTaskProbe.Observe(call).Outcome, Outcome<string>.OfValue(expected), text);
                    Assert.That(successCalls, Is.EqualTo(receiver.IsSuccess ? 1 : 0), text + ": invocations of onSuccess");
                    Assert.That(failureCalls, Is.EqualTo(receiver.IsSuccess ? 0 : 1), text + ": invocations of onFailure");
                }

                OnlyItsBranchRan("Match(Result, async onSuccess, async onFailure)", () => receiver.Match(onSuccessAsync, onFailureAsync));
                OnlyItsBranchRan("Match(Result, async onSuccess, onFailure)", () => receiver.Match(onSuccessAsync, onFailure));
                OnlyItsBranchRan("Match(Result, onSuccess, async onFailure)", () => receiver.Match(onSuccess, onFailureAsync));
                OnlyItsBranchRan("Match(UniTask<Result>, onSuccess, onFailure)", () => Completed(receiver).Match(onSuccess, onFailure));
                OnlyItsBranchRan("Match(UniTask<Result>, async onSuccess, async onFailure)", () => Completed(receiver).Match(onSuccessAsync, onFailureAsync));
                OnlyItsBranchRan("Match(UniTask<Result>, async onSuccess, onFailure)", () => Completed(receiver).Match(onSuccessAsync, onFailure));
                OnlyItsBranchRan("Match(UniTask<Result>, onSuccess, async onFailure)", () => Completed(receiver).Match(onSuccess, onFailureAsync));
            }
        }

        [Test]
        public void Match_UniTask_A5_EachInputTaskIsAwaitedOnce_OnlyTheTaskOfTheBranchThatRuns()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var success = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);
                var sync = receiver.Match(x => "sync " + x, e => "sync " + e);

                UniTaskRules.CallbackTaskAwaitedOnce("Match(Result, async onSuccess, async onFailure)" + text, "async", true,
                    branch => receiver.Match(x => branch(), e => branch()), "async");
                UniTaskRules.CallbackTaskAwaitedOnce("Match(Result, async onSuccess, onFailure)" + text, "async", success,
                    branch => receiver.Match(x => branch(), e => "sync " + e), success ? "async" : sync);
                UniTaskRules.CallbackTaskAwaitedOnce("Match(Result, onSuccess, async onFailure)" + text, "async", !success,
                    branch => receiver.Match(x => "sync " + x, e => branch()), success ? sync : "async");
                UniTaskRules.ReceiverAwaitedOnce("Match(UniTask<Result>, onSuccess, onFailure)" + text, receiver,
                    t => t.Match(x => "sync " + x, e => "sync " + e), sync);
                UniTaskRules.BothAwaitedOnce("Match(UniTask<Result>, async onSuccess, async onFailure)" + text, receiver, "async", true,
                    (t, branch) => t.Match(x => branch(), e => branch()), "async");
                UniTaskRules.BothAwaitedOnce("Match(UniTask<Result>, async onSuccess, onFailure)" + text, receiver, "async", success,
                    (t, branch) => t.Match(x => branch(), e => "sync " + e), success ? "async" : sync);
                UniTaskRules.BothAwaitedOnce("Match(UniTask<Result>, onSuccess, async onFailure)" + text, receiver, "async", !success,
                    (t, branch) => t.Match(x => "sync " + x, e => branch()), success ? sync : "async");
            }
        }

        [Test]
        public void Match_UniTask_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            Func<int, string> onSuccess = x => "ok:" + x;
            Func<string, string> onFailure = e => "failed:" + e;
            Func<int, UniTask<string>> onSuccessAsync = x => Completed(onSuccess(x));
            Func<string, UniTask<string>> onFailureAsync = e => Completed(onFailure(e));

            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.Match(onSuccess, onFailure);
                var text = ", receiver " + Describe.Value(receiver);

                UniTaskRules.CompletesSynchronously("Match(Result, async onSuccess, async onFailure)" + text, () => receiver.Match(onSuccessAsync, onFailureAsync), expected);
                UniTaskRules.CompletesSynchronously("Match(Result, async onSuccess, onFailure)" + text, () => receiver.Match(onSuccessAsync, onFailure), expected);
                UniTaskRules.CompletesSynchronously("Match(Result, onSuccess, async onFailure)" + text, () => receiver.Match(onSuccess, onFailureAsync), expected);
                UniTaskRules.CompletesSynchronously("Match(UniTask<Result>, onSuccess, onFailure)" + text, () => Completed(receiver).Match(onSuccess, onFailure), expected);
                UniTaskRules.CompletesSynchronously("Match(UniTask<Result>, async onSuccess, async onFailure)" + text, () => Completed(receiver).Match(onSuccessAsync, onFailureAsync), expected);
                UniTaskRules.CompletesSynchronously("Match(UniTask<Result>, async onSuccess, onFailure)" + text, () => Completed(receiver).Match(onSuccessAsync, onFailure), expected);
                UniTaskRules.CompletesSynchronously("Match(UniTask<Result>, onSuccess, async onFailure)" + text, () => Completed(receiver).Match(onSuccess, onFailureAsync), expected);
            }
        }

        [Test]
        public void Match_UniTask_X7_AThrownCancellation_IsANewInstanceUntilTheMethodHasSuspended_Issue78()
        {
            var thrown = UniTaskRules.Cancellation("Match X7 token");
            Func<int, string> onSuccess = x => throw thrown;
            Func<string, string> onFailure = e => throw thrown;
            Func<int, UniTask<string>> onSuccessAsync = x => throw thrown;
            Func<string, UniTask<string>> onFailureAsync = e => throw thrown;
            Func<int, string> unused = x => "unused";
            Func<string, string> unusedFailure = e => "unused";
            var receivers = new[] { new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>(), new ManualUniTask<Result<int, string>>() };
            var branchTask = new ManualUniTask<string>();

            UniTaskRules.ANewInstanceWithTheSameToken("Match(Result, async onSuccess, async onFailure)", () => Ok.Match(onSuccessAsync, onFailureAsync), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(Result, async onSuccess, onFailure)", () => Ok.Match(onSuccessAsync, unusedFailure), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(Result, onSuccess, async onFailure), onSuccess throws", () => Ok.Match(onSuccess, onFailureAsync), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(Result, onSuccess, async onFailure)", () => Err.Match(unused, onFailureAsync), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(completed UniTask<Result>, onSuccess, onFailure)", () => Completed(Err).Match(unused, onFailure), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(completed UniTask<Result>, async onSuccess, async onFailure)", () => Completed(Ok).Match(onSuccessAsync, onFailureAsync), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(completed UniTask<Result>, async onSuccess, onFailure)", () => Completed(Ok).Match(onSuccessAsync, unusedFailure), thrown);
            UniTaskRules.ANewInstanceWithTheSameToken("Match(completed UniTask<Result>, onSuccess, async onFailure)", () => Completed(Err).Match(unused, onFailureAsync), thrown);

            UniTaskRules.TheSameInstanceAfterASuspension("Match(pending UniTask<Result>, onSuccess, onFailure)",
                () => receivers[0].Task.Match(onSuccess, unusedFailure), () => receivers[0].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Match(pending UniTask<Result>, async onSuccess, onFailure)",
                () => receivers[1].Task.Match(onSuccessAsync, unusedFailure), () => receivers[1].SetResult(Ok), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Match(pending UniTask<Result>, onSuccess, async onFailure)",
                () => receivers[2].Task.Match(unused, onFailureAsync), () => receivers[2].SetResult(Err), thrown);
            UniTaskRules.TheSameInstanceAfterASuspension("Match(Result, async onSuccess whose pending task is canceled, onFailure)",
                () => Ok.Match(x => branchTask.Task, unusedFailure), () => branchTask.SetException(thrown), thrown);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ---------------------------------------------------------------------------

        [Test]
        public void Match_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Binary<Result<int, string>, int, string, string>(
                "Result.Match", AsyncReceivers, x => "ok:" + x, e => "failed:" + e,
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f),
                (r, s, f) => r.Match(s, f));
        }

        [Test]
        public void Match_Awaitable_TheTaskOfTheBranchThatDoesNotRun_IsNeverCreated()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var successCalls = 0;
                var failureCalls = 0;
                Func<int, string> onSuccess = x =>
                {
                    successCalls++;
                    return "ok:" + x;
                };
                Func<string, string> onFailure = e =>
                {
                    failureCalls++;
                    return "failed:" + e;
                };
                Func<int, Awaitable<string>> onSuccessAsync = x => AwaitableRules.Completed(onSuccess(x));
                Func<string, Awaitable<string>> onFailureAsync = e => AwaitableRules.Completed(onFailure(e));
                var expected = receiver.IsSuccess ? "ok:" + Value : "failed:" + Error;

                void OnlyItsBranchRan(string overload, Func<Awaitable<string>> call)
                {
                    successCalls = 0;
                    failureCalls = 0;
                    var text = overload + ", receiver " + Describe.Value(receiver);

                    Expect.Equal(AwaitableProbe.Observe(call).Outcome, Outcome<string>.OfValue(expected), text);
                    Assert.That(successCalls, Is.EqualTo(receiver.IsSuccess ? 1 : 0), text + ": invocations of onSuccess");
                    Assert.That(failureCalls, Is.EqualTo(receiver.IsSuccess ? 0 : 1), text + ": invocations of onFailure");
                }

                OnlyItsBranchRan("Match(Result, async onSuccess, async onFailure)", () => receiver.Match(onSuccessAsync, onFailureAsync));
                OnlyItsBranchRan("Match(Result, async onSuccess, onFailure)", () => receiver.Match(onSuccessAsync, onFailure));
                OnlyItsBranchRan("Match(Result, onSuccess, async onFailure)", () => receiver.Match(onSuccess, onFailureAsync));
                OnlyItsBranchRan("Match(Awaitable<Result>, onSuccess, onFailure)", () => AwaitableRules.Completed(receiver).Match(onSuccess, onFailure));
                OnlyItsBranchRan("Match(Awaitable<Result>, async onSuccess, async onFailure)", () => AwaitableRules.Completed(receiver).Match(onSuccessAsync, onFailureAsync));
                OnlyItsBranchRan("Match(Awaitable<Result>, async onSuccess, onFailure)", () => AwaitableRules.Completed(receiver).Match(onSuccessAsync, onFailure));
                OnlyItsBranchRan("Match(Awaitable<Result>, onSuccess, async onFailure)", () => AwaitableRules.Completed(receiver).Match(onSuccess, onFailureAsync));
            }
        }

        [Test]
        public void Match_Awaitable_A5_EachInputTaskIsAwaitedOnce_OnlyTheTaskOfTheBranchThatRuns()
        {
            foreach (var receiver in new[] { Ok, Err })
            {
                var success = receiver.IsSuccess;
                var text = ", receiver " + Describe.Value(receiver);
                var sync = receiver.Match(x => "sync " + x, e => "sync " + e);

                AwaitableRules.CallbackTaskAwaitedOnce("Match(Result, async onSuccess, async onFailure)" + text, "async", true,
                    branch => receiver.Match(x => branch(), e => branch()), "async");
                AwaitableRules.CallbackTaskAwaitedOnce("Match(Result, async onSuccess, onFailure)" + text, "async", success,
                    branch => receiver.Match(x => branch(), e => "sync " + e), success ? "async" : sync);
                AwaitableRules.CallbackTaskAwaitedOnce("Match(Result, onSuccess, async onFailure)" + text, "async", !success,
                    branch => receiver.Match(x => "sync " + x, e => branch()), success ? sync : "async");
                AwaitableRules.ReceiverAwaitedOnce("Match(Awaitable<Result>, onSuccess, onFailure)" + text, receiver,
                    t => t.Match(x => "sync " + x, e => "sync " + e), sync);
                AwaitableRules.BothAwaitedOnce("Match(Awaitable<Result>, async onSuccess, async onFailure)" + text, receiver, "async", true,
                    (t, branch) => t.Match(x => branch(), e => branch()), "async");
                AwaitableRules.BothAwaitedOnce("Match(Awaitable<Result>, async onSuccess, onFailure)" + text, receiver, "async", success,
                    (t, branch) => t.Match(x => branch(), e => "sync " + e), success ? "async" : sync);
                AwaitableRules.BothAwaitedOnce("Match(Awaitable<Result>, onSuccess, async onFailure)" + text, receiver, "async", !success,
                    (t, branch) => t.Match(x => "sync " + x, e => branch()), success ? sync : "async");
            }
        }

        [Test]
        public void Match_Awaitable_A6_WithCompletedInputs_EveryOverloadCompletesSynchronously()
        {
            Func<int, string> onSuccess = x => "ok:" + x;
            Func<string, string> onFailure = e => "failed:" + e;
            Func<int, Awaitable<string>> onSuccessAsync = x => AwaitableRules.Completed(onSuccess(x));
            Func<string, Awaitable<string>> onFailureAsync = e => AwaitableRules.Completed(onFailure(e));

            foreach (var receiver in AsyncReceivers)
            {
                var expected = receiver.Match(onSuccess, onFailure);
                var text = ", receiver " + Describe.Value(receiver);

                AwaitableRules.CompletesSynchronously("Match(Result, async onSuccess, async onFailure)" + text, () => receiver.Match(onSuccessAsync, onFailureAsync), expected);
                AwaitableRules.CompletesSynchronously("Match(Result, async onSuccess, onFailure)" + text, () => receiver.Match(onSuccessAsync, onFailure), expected);
                AwaitableRules.CompletesSynchronously("Match(Result, onSuccess, async onFailure)" + text, () => receiver.Match(onSuccess, onFailureAsync), expected);
                AwaitableRules.CompletesSynchronously("Match(Awaitable<Result>, onSuccess, onFailure)" + text, () => AwaitableRules.Completed(receiver).Match(onSuccess, onFailure), expected);
                AwaitableRules.CompletesSynchronously("Match(Awaitable<Result>, async onSuccess, async onFailure)" + text, () => AwaitableRules.Completed(receiver).Match(onSuccessAsync, onFailureAsync), expected);
                AwaitableRules.CompletesSynchronously("Match(Awaitable<Result>, async onSuccess, onFailure)" + text, () => AwaitableRules.Completed(receiver).Match(onSuccessAsync, onFailure), expected);
                AwaitableRules.CompletesSynchronously("Match(Awaitable<Result>, onSuccess, async onFailure)" + text, () => AwaitableRules.Completed(receiver).Match(onSuccess, onFailureAsync), expected);
            }
        }

        [Test]
        public void Match_Awaitable_X7_AThrownCancellation_IsTheThrownInstanceWhetherOrNotTheMethodHasSuspended_Issue78()
        {
            var thrown = AwaitableRules.Cancellation("Match X7 token");
            Func<int, string> onSuccess = x => throw thrown;
            Func<string, string> onFailure = e => throw thrown;
            Func<int, Awaitable<string>> onSuccessAsync = x => throw thrown;
            Func<string, Awaitable<string>> onFailureAsync = e => throw thrown;
            Func<int, string> unused = x => "unused";
            Func<string, string> unusedFailure = e => "unused";
            var receivers = new[] { new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>(), new ManualAwaitable<Result<int, string>>() };
            var branchTask = new ManualAwaitable<string>();

            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(Result, async onSuccess, async onFailure)", () => Ok.Match(onSuccessAsync, onFailureAsync), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(Result, async onSuccess, onFailure)", () => Ok.Match(onSuccessAsync, unusedFailure), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(Result, onSuccess, async onFailure), onSuccess throws", () => Ok.Match(onSuccess, onFailureAsync), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(Result, onSuccess, async onFailure)", () => Err.Match(unused, onFailureAsync), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(completed Awaitable<Result>, onSuccess, onFailure)", () => AwaitableRules.Completed(Err).Match(unused, onFailure), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(completed Awaitable<Result>, async onSuccess, async onFailure)", () => AwaitableRules.Completed(Ok).Match(onSuccessAsync, onFailureAsync), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(completed Awaitable<Result>, async onSuccess, onFailure)", () => AwaitableRules.Completed(Ok).Match(onSuccessAsync, unusedFailure), thrown);
            AwaitableRules.TheThrownInstanceWithoutSuspending("Match(completed Awaitable<Result>, onSuccess, async onFailure)", () => AwaitableRules.Completed(Err).Match(unused, onFailureAsync), thrown);

            AwaitableRules.TheThrownInstanceAfterASuspension("Match(pending Awaitable<Result>, onSuccess, onFailure)",
                () => receivers[0].Task.Match(onSuccess, unusedFailure), () => receivers[0].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Match(pending Awaitable<Result>, async onSuccess, onFailure)",
                () => receivers[1].Task.Match(onSuccessAsync, unusedFailure), () => receivers[1].SetResult(Ok), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Match(pending Awaitable<Result>, onSuccess, async onFailure)",
                () => receivers[2].Task.Match(unused, onFailureAsync), () => receivers[2].SetResult(Err), thrown);
            AwaitableRules.TheThrownInstanceAfterASuspension("Match(Result, async onSuccess whose pending task is canceled, onFailure)",
                () => Ok.Match(x => branchTask.Task, unusedFailure), () => branchTask.SetException(thrown), thrown);
        }
#endif
    }
}
