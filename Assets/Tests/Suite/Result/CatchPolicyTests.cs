using System;
using System.Threading;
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
    /// The overloads of Result.Of, MapSafe, BindSafe and TapSafe that take a <see cref="CatchPolicy"/> (#106;
    /// behavior-contract.md, section 5 and X2). With IncludeCancellation such an overload is its overload without a
    /// policy. With PropagateCancellation an OperationCanceledException of the callback is not handed to the handler:
    /// a synchronous overload lets it leave, an asynchronous one returns a canceled task. Every overload with a policy
    /// is a row of a table below, next to its overload without one, and each rule is checked over the whole table.
    /// </summary>
    public sealed class CatchPolicyTests
    {
        private const string Handled = "handled";
        private const CatchPolicy Include = CatchPolicy.IncludeCancellation;
        private const CatchPolicy Propagate = CatchPolicy.PropagateCancellation;

        private static readonly CatchPolicy[] BothPolicies = { Include, Propagate };

        private static readonly CancellationToken CallbackToken = CancelTokens.Create("CatchPolicy callback token");

        private static int Doubled(int x) => x * 2 + 1;

        private static Result<int, string> Bound(int x) => x > 0 ? Result<int, string>.Success(x * 2 + 1) : Result<int, string>.Failure("bound " + x);

        // ---- the synchronous overloads -------------------------------------------------------------

        /// <summary>
        /// One synchronous overload with a policy, and its overload without one. Both take the receiver (Result.Of has
        /// none and ignores it), what the callback does before it returns, and the handler.
        /// </summary>
        private sealed class SyncOverload
        {
            public SyncOverload(
                string name,
                Func<Result<int, string>, Action, Func<Exception, string>, CatchPolicy, Result<int, string>> call,
                Func<Result<int, string>, Action, Func<Exception, string>, Result<int, string>> withoutAPolicy)
            {
                Name = name;
                Call = call;
                WithoutAPolicy = withoutAPolicy;
            }

            public string Name { get; }

            public Func<Result<int, string>, Action, Func<Exception, string>, CatchPolicy, Result<int, string>> Call { get; }

            public Func<Result<int, string>, Action, Func<Exception, string>, Result<int, string>> WithoutAPolicy { get; }
        }

        private static T After<T>(Action body, T value)
        {
            body();
            return value;
        }

        private static readonly SyncOverload[] SyncOverloads =
        {
            new SyncOverload(
                "Result.Of(func, errorConverter, policy)",
                (r, body, h, p) => Result.Of(() => After(body, Doubled(Value)), h, p),
                (r, body, h) => Result.Of(() => After(body, Doubled(Value)), h)),
            new SyncOverload(
                "MapSafe(selector, errorHandler, policy)",
                (r, body, h, p) => r.MapSafe(x => After(body, Doubled(x)), h, p),
                (r, body, h) => r.MapSafe(x => After(body, Doubled(x)), h)),
            new SyncOverload(
                "BindSafe(binder, errorHandler, policy)",
                (r, body, h, p) => r.BindSafe(x => After(body, Bound(x)), h, p),
                (r, body, h) => r.BindSafe(x => After(body, Bound(x)), h)),
            new SyncOverload(
                "TapSafe(Action<T>, errorHandler, policy)",
                (r, body, h, p) => r.TapSafe(x => body(), h, p),
                (r, body, h) => r.TapSafe(x => body(), h)),
            new SyncOverload(
                "TapSafe(Action, errorHandler, policy)",
                (r, body, h, p) => r.TapSafe(() => body(), h, p),
                (r, body, h) => r.TapSafe(() => body(), h)),
        };

        private static readonly Result<int, string>[] SyncReceivers = { Ok, Result<int, string>.Success(0), Err, default };

        [Test]
        public void CatchPolicy_IncludeCancellation_IsTheDefaultValue()
        {
            Assert.That(default(CatchPolicy), Is.EqualTo(CatchPolicy.IncludeCancellation));
            Assert.That((int)CatchPolicy.IncludeCancellation, Is.EqualTo(0));
            Assert.That((int)CatchPolicy.PropagateCancellation, Is.EqualTo(1));
        }

        [Test]
        public void CatchPolicy_Propagate_ACancellationTheCallbackThrows_LeavesAsTheSameInstance_TheHandlerDoesNotRun()
        {
            foreach (var overload in SyncOverloads)
            {
                foreach (var canceled in new[] { new OperationCanceledException(CallbackToken), new CallbackCanceledException(CallbackToken) })
                {
                    var ran = 0;
                    var handled = 0;

                    var outcome = Run(() => overload.Call(
                        Ok,
                        () =>
                        {
                            ran++;
                            throw canceled;
                        },
                        e =>
                        {
                            handled++;
                            return Handled;
                        },
                        Propagate));

                    var what = overload.Name + ", " + canceled.GetType().Name;
                    Expect.Equal(outcome, Outcome<Result<int, string>>.Threw(canceled), what);
                    Assert.That(ran, Is.EqualTo(1), what + ": invocations of the callback");
                    Assert.That(handled, Is.EqualTo(0), what + ": the handler ran for a cancellation");
                }
            }
        }

        [Test]
        public void CatchPolicy_Propagate_ANullHandler_IsNotCalledForACancellation()
        {
            foreach (var overload in SyncOverloads)
            {
                var canceled = new OperationCanceledException(CallbackToken);

                var outcome = Run(() => overload.Call(Ok, () => throw canceled, null, Propagate));

                Expect.Equal(outcome, Outcome<Result<int, string>>.Threw(canceled), overload.Name);
            }
        }

        [Test]
        public void CatchPolicy_Propagate_AnyOtherException_BecomesAFailure_TheHandlerReceivesTheThrownInstanceOnce()
        {
            foreach (var overload in SyncOverloads)
            {
                var boom = new InvalidOperationException("boom");
                var trace = new Trace();

                var result = overload.Call(
                    Ok,
                    () => throw boom,
                    e =>
                    {
                        trace.Add("handler", e);
                        return Handled;
                    },
                    Propagate);

                Expect.Equal(result, Result<int, string>.Failure(Handled), overload.Name);
                Expect.Equal(trace, TraceOf(("handler", boom)), overload.Name);
            }
        }

        [Test]
        public void CatchPolicy_Include_ACancellationTheCallbackThrows_BecomesAFailure_AsWithoutAPolicy_Issue59()
        {
            // Declared deviation X2 (#59), which IncludeCancellation keeps: the handler receives the cancellation.
            foreach (var overload in SyncOverloads)
            {
                var canceled = new OperationCanceledException(CallbackToken);
                var trace = new Trace();
                var reference = new Trace();
                Func<Trace, Func<Exception, string>> handler = to => e =>
                {
                    to.Add("handler", e);
                    return Handled;
                };

                var result = overload.Call(Ok, () => throw canceled, handler(trace), Include);
                var withoutAPolicy = overload.WithoutAPolicy(Ok, () => throw canceled, handler(reference));

                Expect.Equal(result, Result<int, string>.Failure(Handled), overload.Name);
                Expect.Equal(result, withoutAPolicy, overload.Name + ": the overload without a policy");
                Expect.Equal(trace, TraceOf(("handler", canceled)), overload.Name);
                Expect.Equal(trace, reference, overload.Name + ": the overload without a policy");
            }
        }

        [Test]
        public void CatchPolicy_AValueThatIsNotDefined_BehavesAsIncludeCancellation()
        {
            foreach (var overload in SyncOverloads)
            {
                foreach (var policy in new[] { (CatchPolicy)2, (CatchPolicy)(-1) })
                {
                    var canceled = new OperationCanceledException(CallbackToken);
                    var trace = new Trace();

                    var result = overload.Call(
                        Ok,
                        () => throw canceled,
                        e =>
                        {
                            trace.Add("handler", e);
                            return Handled;
                        },
                        policy);

                    Expect.Equal(result, Result<int, string>.Failure(Handled), overload.Name + ", policy " + (int)policy);
                    Expect.Equal(trace, TraceOf(("handler", canceled)), overload.Name + ", policy " + (int)policy);
                }
            }
        }

        [Test]
        public void CatchPolicy_EitherPolicy_WhenNothingIsThrown_IsTheOverloadWithoutAPolicy()
        {
            foreach (var overload in SyncOverloads)
            {
                foreach (var receiver in SyncReceivers)
                {
                    foreach (var policy in BothPolicies)
                    {
                        var ran = 0;
                        var expectedRuns = 0;
                        var handled = 0;
                        Func<Exception, string> handler = e =>
                        {
                            handled++;
                            return Handled;
                        };

                        var result = overload.Call(receiver, () => ran++, handler, policy);
                        var withoutAPolicy = overload.WithoutAPolicy(receiver, () => expectedRuns++, handler);

                        var what = overload.Name + ", " + policy + ", receiver " + Describe.Value(receiver);
                        Expect.Equal(result, withoutAPolicy, what);
                        Assert.That(ran, Is.EqualTo(expectedRuns), what + ": invocations of the callback");
                        Assert.That(handled, Is.EqualTo(0), what + ": the handler ran");
                    }
                }
            }
        }

        [Test]
        public void CatchPolicy_Propagate_OnFailure_RunsNeitherCallback_AndKeepsTheError()
        {
            foreach (var overload in SyncOverloads)
            {
                if (overload.Name.StartsWith("Result.Of", StringComparison.Ordinal)) continue;
                var ran = 0;
                var handled = 0;

                var result = overload.Call(
                    Err,
                    () => ran++,
                    e =>
                    {
                        handled++;
                        return Handled;
                    },
                    Propagate);

                Expect.Equal(result, Err, overload.Name);
                Assert.That(ran + handled, Is.EqualTo(0), overload.Name + ": a callback ran off-path");
            }
        }

        [Test]
        public void CatchPolicy_Propagate_AHandlerThatThrows_Propagates_ACancellationOfTheHandlerToo()
        {
            // The handler is not protected, with either policy: what it throws leaves the call.
            foreach (var overload in SyncOverloads)
            {
                foreach (var thrownByTheHandler in new Exception[] { new ArgumentException("handler"), new OperationCanceledException(CallbackToken) })
                {
                    var boom = new InvalidOperationException("callback");
                    var trace = new Trace();

                    var outcome = Run(() => overload.Call(
                        Ok,
                        () => throw boom,
                        e =>
                        {
                            trace.Add("handler", e);
                            throw thrownByTheHandler;
                        },
                        Propagate));

                    Expect.Equal(outcome, Outcome<Result<int, string>>.Threw(thrownByTheHandler), overload.Name);
                    Expect.Equal(trace, TraceOf(("handler", boom)), overload.Name);
                }
            }
        }

        [Test]
        public void CatchPolicy_Propagate_ANullCallback_IsConverted_AsWithoutAPolicy()
        {
            Func<int> func = null;
            Func<int, int> selector = null;
            Func<int, Result<int, string>> binder = null;
            Action<int> action = null;
            Action parameterless = null;
            Func<Exception, string> typeName = e => e.GetType().Name;
            var converted = Result<int, string>.Failure("NullReferenceException");

            Expect.Equal(Result.Of(func, typeName, Propagate), converted, "Result.Of");
            Expect.Equal(Ok.MapSafe(selector, typeName, Propagate), converted, "MapSafe");
            Expect.Equal(Ok.BindSafe(binder, typeName, Propagate), converted, "BindSafe");
            Expect.Equal(Ok.TapSafe(action, typeName, Propagate), converted, "TapSafe(Action<T>)");
            Expect.Equal(Ok.TapSafe(parameterless, typeName, Propagate), converted, "TapSafe(Action)");
            Expect.Equal(Err.MapSafe(selector, typeName, Propagate), Err, "MapSafe, off-path");
            Expect.Equal(Err.BindSafe(binder, typeName, Propagate), Err, "BindSafe, off-path");
            Expect.Equal(Err.TapSafe(action, typeName, Propagate), Err, "TapSafe(Action<T>), off-path");
            Expect.Equal(Err.TapSafe(parameterless, typeName, Propagate), Err, "TapSafe(Action), off-path");
        }

#if NOPE_UNITASK || NOPE_AWAITABLE
        // ---- the asynchronous overloads: the rules, for either flavor ---------------------------------

        private static readonly CancellationToken SourceToken = CancelTokens.Create("CatchPolicy receiver token");

        /// <summary>The Results an overload is called on, or its receiver task completes with. Result.Of has no receiver: one case.</summary>
        private static Result<int, string>[] ReceiverValues<TTask>(PolicyOverload<TTask> overload)
        {
            return overload.Receiver == PolicyReceiver.None ? new[] { Ok } : new[] { Ok, Err };
        }

        /// <summary>The states of the receiver of an overload: a Result receiver has one, a task receiver the six states of a task.</summary>
        private static AsyncMode[] ReceiverModes<TTask>(PolicyOverload<TTask> overload)
        {
            return overload.TaskReceiver ? AsyncModes.ForTasks : new[] { AsyncMode.CompletedValue };
        }

        /// <summary>The behaviors of the callback of an overload.</summary>
        private static AsyncMode[] CallbackModes<TTask>(PolicyOverload<TTask> overload)
        {
            return overload.AsyncCallback ? AsyncModes.ForAsyncCallbacks : AsyncModes.ForSyncCallbacks;
        }

        /// <summary>
        /// Calls one overload, with a policy or (<paramref name="policy"/> null) its overload without one, and drives it to its
        /// end: the receiver task first, then the task of the callback. Nothing may happen before its input has completed.
        /// </summary>
        private static PolicyRun Drive<TTask>(
            PolicyOverload<TTask> overload,
            Result<int, string> receiver,
            AsyncMode receiverMode,
            AsyncMode callbackMode,
            CatchPolicy? policy,
            PolicyExceptions exceptions,
            Func<Func<TTask>, Probe<Result<int, string>>> observe,
            Func<Exception, string> handler = null)
        {
            var name = overload.Name + (policy.HasValue ? ", " + policy.Value : ", without a policy") + ": receiver " + Describe.Value(receiver)
                       + (overload.TaskReceiver ? "/" + receiverMode : "") + ", callback " + callbackMode;
            var run = new PolicyRun(name, exceptions);
            var inputs = new PolicyInputs(
                receiver,
                overload.TaskReceiver ? new Scripted<Result<int, string>>("source", receiverMode, receiver, exceptions.SourceFault, exceptions.SourceCancel) : null,
                new PolicyCallback(callbackMode, exceptions.Fault, exceptions.Cancel),
                e =>
                {
                    run.HandlerCalls++;
                    run.Handled = e;
                    return handler == null ? Handled : handler(e);
                },
                policy ?? Include);
            run.Callback = inputs.Callback;

            var probe = observe(() => policy.HasValue ? overload.Call(inputs) : overload.WithoutAPolicy(inputs));

            Assert.That(probe.Outcome.Kind, Is.Not.EqualTo(OutcomeKind.Threw), name + ": threw synchronously (A1): " + probe.Outcome);
            if (inputs.Source != null && inputs.Source.IsPending)
            {
                Assert.That(probe.IsPending, Is.True, name + ": completed before its receiver: " + probe.Outcome);
                Assert.That(inputs.Callback.Invocations, Is.EqualTo(0), name + ": the callback ran before the receiver completed");
                inputs.Source.Release();
                run.Suspended = true;
            }

            if (inputs.Callback.Task != null && inputs.Callback.Task.IsPending)
            {
                Assert.That(probe.IsPending, Is.True, name + ": completed before the task of its callback: " + probe.Outcome);
                inputs.Callback.Task.Release();
                run.Suspended = true;
            }

            Assert.That(probe.IsCompleted, Is.True, name + ": never completed");
            Assert.That(probe.CompletionCount, Is.EqualTo(1), name + ": completions");
            run.Outcome = probe.Outcome;
            return run;
        }

        /// <summary>The two runs ended the same way, ran the callbacks as often, and handed the handler the same exception.</summary>
        private static void EndedTheSameWay(PolicyRun actual, PolicyRun expected)
        {
            Expect.Equal(actual.Outcome, expected.Outcome, actual.Name);
            Assert.That(actual.Names(actual.Outcome.Exception), Is.EqualTo(expected.Names(expected.Outcome.Exception)), actual.Name + ": the exception of the returned task");
            Assert.That(actual.Callback.Invocations, Is.EqualTo(expected.Callback.Invocations), actual.Name + ": invocations of the callback");
            Assert.That(actual.HandlerCalls, Is.EqualTo(expected.HandlerCalls), actual.Name + ": invocations of the handler");
            Assert.That(actual.Names(actual.Handled), Is.EqualTo(expected.Names(expected.Handled)), actual.Name + ": what the handler received");
        }

        /// <summary>
        /// IncludeCancellation keeps the behavior of the overload without a policy, in every state of the receiver and for
        /// everything the callback does: the same outcome, the same exception instance or replacement (X7), the same calls.
        /// </summary>
        private static int IncludeIsTheOverloadWithoutAPolicy<TTask>(PolicyOverload<TTask>[] overloads, Func<Func<TTask>, Probe<Result<int, string>>> observe)
        {
            var cases = 0;
            foreach (var overload in overloads)
            {
                foreach (var receiver in ReceiverValues(overload))
                {
                    foreach (var receiverMode in ReceiverModes(overload))
                    {
                        foreach (var callbackMode in CallbackModes(overload))
                        {
                            var exceptions = new PolicyExceptions(CallbackToken, SourceToken);
                            EndedTheSameWay(
                                Drive(overload, receiver, receiverMode, callbackMode, Include, exceptions, observe),
                                Drive(overload, receiver, receiverMode, callbackMode, null, exceptions, observe));
                            cases++;
                        }
                    }
                }
            }

            return cases;
        }

        /// <summary>
        /// PropagateCancellation changes one thing: what happens to a cancellation of the callback. Whenever the callback does
        /// not run, returns, or fails with any other exception, the overload is its overload without a policy. A canceled or
        /// faulted receiver task is such a case: it ends the returned task, with either policy, and reaches no callback.
        /// </summary>
        private static int PropagateIsTheOverloadWithoutAPolicyUnlessTheCallbackIsCanceled<TTask>(
            PolicyOverload<TTask>[] overloads, Func<Func<TTask>, Probe<Result<int, string>>> observe)
        {
            var cases = 0;
            foreach (var overload in overloads)
            {
                foreach (var receiver in ReceiverValues(overload))
                {
                    foreach (var receiverMode in ReceiverModes(overload))
                    {
                        foreach (var callbackMode in CallbackModes(overload))
                        {
                            var callbackRuns = receiver.IsSuccess && AsyncModes.IsValue(receiverMode);
                            if (callbackRuns && AsyncModes.IsCancel(callbackMode)) continue;

                            var exceptions = new PolicyExceptions(CallbackToken, SourceToken);
                            var run = Drive(overload, receiver, receiverMode, callbackMode, Propagate, exceptions, observe);
                            EndedTheSameWay(run, Drive(overload, receiver, receiverMode, callbackMode, null, exceptions, observe));
                            if (!callbackRuns) Assert.That(run.Callback.Invocations + run.HandlerCalls, Is.EqualTo(0), run.Name + ": a callback ran off-path");
                            cases++;
                        }
                    }
                }
            }

            return cases;
        }

        /// <summary>
        /// PropagateCancellation: a cancellation of the callback cancels the returned task, with the token of the cancellation,
        /// and the handler does not run. The callback ends with a cancellation when it throws one, when its task is canceled,
        /// and when its task fails with an OperationCanceledException. <paramref name="leftAs"/> checks which instance left,
        /// when the callback gave one: the flavors differ (X7).
        /// </summary>
        private static int PropagateCancelsTheTask<TTask>(
            PolicyOverload<TTask>[] overloads, Func<Func<TTask>, Probe<Result<int, string>>> observe, Action<PolicyRun, OperationCanceledException> leftAs)
        {
            var cases = 0;
            foreach (var overload in overloads)
            {
                foreach (var receiverMode in overload.TaskReceiver ? new[] { AsyncMode.CompletedValue, AsyncMode.PendingValue } : new[] { AsyncMode.CompletedValue })
                {
                    foreach (var callbackMode in CallbackModes(overload))
                    {
                        // SyncThrow would throw the same instance as SyncCancel does.
                        if (AsyncModes.IsValue(callbackMode) || callbackMode == AsyncMode.SyncThrow) continue;

                        // A cancel mode cancels the task with the token, or throws the instance. A fault mode carries the instance.
                        var exceptions = new PolicyExceptions(CallbackToken, SourceToken);
                        if (!AsyncModes.IsCancel(callbackMode)) exceptions = exceptions.WithACancellationAsTheFault();
                        var thrown = exceptions.Cancel;

                        var run = Drive(overload, Ok, receiverMode, callbackMode, Propagate, exceptions, observe);

                        Expect.Equal(run.Outcome, Outcome<Result<int, string>>.Canceled(thrown.CancellationToken), run.Name);
                        Assert.That(run.HandlerCalls, Is.EqualTo(0), run.Name + ": the handler ran for a cancellation");
                        Assert.That(run.Callback.Invocations, Is.EqualTo(1), run.Name + ": invocations of the callback");
                        var givesTheInstance = callbackMode != AsyncMode.CompletedCancel && callbackMode != AsyncMode.PendingCancel;
                        if (givesTheInstance) leftAs(run, thrown);
                        cases++;
                    }
                }
            }

            return cases;
        }

        /// <summary>PropagateCancellation: the handler is not protected. What it throws for another exception faults the returned task.</summary>
        private static int PropagateAHandlerThatThrowsFaultsTheTask<TTask>(PolicyOverload<TTask>[] overloads, Func<Func<TTask>, Probe<Result<int, string>>> observe)
        {
            var cases = 0;
            foreach (var overload in overloads)
            {
                foreach (var receiverMode in overload.TaskReceiver ? new[] { AsyncMode.CompletedValue, AsyncMode.PendingValue } : new[] { AsyncMode.CompletedValue })
                {
                    foreach (var callbackMode in CallbackModes(overload))
                    {
                        if (AsyncModes.IsValue(callbackMode) || AsyncModes.IsCancel(callbackMode)) continue;

                        var thrownByTheHandler = new ArgumentException("handler");
                        var exceptions = new PolicyExceptions(CallbackToken, SourceToken);

                        var run = Drive(overload, Ok, receiverMode, callbackMode, Propagate, exceptions, observe, e => throw thrownByTheHandler);

                        Expect.Equal(run.Outcome, Outcome<Result<int, string>>.Faulted(thrownByTheHandler), run.Name);
                        Assert.That(run.HandlerCalls, Is.EqualTo(1), run.Name + ": invocations of the handler");
                        Assert.That(run.Handled, Is.SameAs(exceptions.Fault), run.Name + ": what the handler received");
                        cases++;
                    }
                }
            }

            return cases;
        }

        // The ways through the thirteen overloads of a flavor. Four have a receiver task and a synchronous callback (6 states
        // of the task, 3 behaviors of the callback), four a receiver task and an asynchronous callback (6 x 8), four a Result
        // receiver and an asynchronous callback (8): each for a successful and for a failed receiver. Result.Of has 8.
        private const int WaysThroughTheOverloads = (2 * ((4 * 6 * 3) + (4 * 6 * 8) + (4 * 8))) + 8;

        // The ways in which the callback runs and ends with a cancellation: the receiver is a success (a Result, or a task that
        // is completed or pending), and a synchronous callback throws it, or an asynchronous one throws it or returns a
        // canceled task, completed or pending.
        private const int WaysTheCallbackIsCanceled = (4 * 2 * 1) + (4 * 2 * 3) + (4 * 3) + 3;

        // The ways in which the callback runs and fails with another exception: as many, a fault for each cancellation.
        private const int WaysTheCallbackFaults = WaysTheCallbackIsCanceled;
#endif

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        private static UniTask<Result<int, string>> UniTaskReceiver(PolicyInputs inputs) => UniTaskEquivalence.Task(inputs.Source);

        private static UniTask<T> UniTaskOf<T>(PolicyInputs inputs, T value) => UniTaskEquivalence.Task(inputs.Callback.Start(value));

        private static UniTask UniTaskOf(PolicyInputs inputs) => UniTaskEquivalence.Task(inputs.Callback.Start());

        /// <summary>The thirteen UniTask overloads with a policy, each next to its overload without one.</summary>
        private static readonly PolicyOverload<UniTask<Result<int, string>>>[] UniTaskOverloads =
        {
            new PolicyOverload<UniTask<Result<int, string>>>(
                "Result.Of(async func)", PolicyReceiver.None, true,
                i => Result.Of(() => UniTaskOf(i, Doubled(Value)), i.Handler, i.Policy),
                i => Result.Of(() => UniTaskOf(i, Doubled(Value)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "MapSafe(Result, async selector)", PolicyReceiver.Result, true,
                i => i.Receiver.MapSafe(x => UniTaskOf(i, Doubled(x)), i.Handler, i.Policy),
                i => i.Receiver.MapSafe(x => UniTaskOf(i, Doubled(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "MapSafe(UniTask<Result>, selector)", PolicyReceiver.Task, false,
                i => UniTaskReceiver(i).MapSafe(x => i.Callback.Run(Doubled(x)), i.Handler, i.Policy),
                i => UniTaskReceiver(i).MapSafe(x => i.Callback.Run(Doubled(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "MapSafe(UniTask<Result>, async selector)", PolicyReceiver.Task, true,
                i => UniTaskReceiver(i).MapSafe(x => UniTaskOf(i, Doubled(x)), i.Handler, i.Policy),
                i => UniTaskReceiver(i).MapSafe(x => UniTaskOf(i, Doubled(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "BindSafe(Result, async binder)", PolicyReceiver.Result, true,
                i => i.Receiver.BindSafe(x => UniTaskOf(i, Bound(x)), i.Handler, i.Policy),
                i => i.Receiver.BindSafe(x => UniTaskOf(i, Bound(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "BindSafe(UniTask<Result>, binder)", PolicyReceiver.Task, false,
                i => UniTaskReceiver(i).BindSafe(x => i.Callback.Run(Bound(x)), i.Handler, i.Policy),
                i => UniTaskReceiver(i).BindSafe(x => i.Callback.Run(Bound(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "BindSafe(UniTask<Result>, async binder)", PolicyReceiver.Task, true,
                i => UniTaskReceiver(i).BindSafe(x => UniTaskOf(i, Bound(x)), i.Handler, i.Policy),
                i => UniTaskReceiver(i).BindSafe(x => UniTaskOf(i, Bound(x)), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(Result, Func<T, UniTask>)", PolicyReceiver.Result, true,
                i => i.Receiver.TapSafe(x => UniTaskOf(i), i.Handler, i.Policy),
                i => i.Receiver.TapSafe(x => UniTaskOf(i), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(UniTask<Result>, Action<T>)", PolicyReceiver.Task, false,
                i => UniTaskReceiver(i).TapSafe(x => i.Callback.Run(), i.Handler, i.Policy),
                i => UniTaskReceiver(i).TapSafe(x => i.Callback.Run(), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(UniTask<Result>, Func<T, UniTask>)", PolicyReceiver.Task, true,
                i => UniTaskReceiver(i).TapSafe(x => UniTaskOf(i), i.Handler, i.Policy),
                i => UniTaskReceiver(i).TapSafe(x => UniTaskOf(i), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(Result, Func<UniTask>)", PolicyReceiver.Result, true,
                i => i.Receiver.TapSafe(() => UniTaskOf(i), i.Handler, i.Policy),
                i => i.Receiver.TapSafe(() => UniTaskOf(i), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(UniTask<Result>, Action)", PolicyReceiver.Task, false,
                i => UniTaskReceiver(i).TapSafe(() => i.Callback.Run(), i.Handler, i.Policy),
                i => UniTaskReceiver(i).TapSafe(() => i.Callback.Run(), i.Handler)),
            new PolicyOverload<UniTask<Result<int, string>>>(
                "TapSafe(UniTask<Result>, Func<UniTask>)", PolicyReceiver.Task, true,
                i => UniTaskReceiver(i).TapSafe(() => UniTaskOf(i), i.Handler, i.Policy),
                i => UniTaskReceiver(i).TapSafe(() => UniTaskOf(i), i.Handler)),
        };

        private static Probe<Result<int, string>> ObserveUniTask(Func<UniTask<Result<int, string>>> call) => UniTaskProbe.Observe(call);

        [Test]
        public void CatchPolicy_UniTask_Include_IsTheOverloadWithoutAPolicy_InEveryOverloadAndInputState()
        {
            Assert.That(UniTaskOverloads.Length, Is.EqualTo(13), "the overloads with a policy");
            Assert.That(IncludeIsTheOverloadWithoutAPolicy(UniTaskOverloads, ObserveUniTask), Is.EqualTo(WaysThroughTheOverloads), "cases");
        }

        [Test]
        public void CatchPolicy_UniTask_Propagate_IsTheOverloadWithoutAPolicy_UnlessTheCallbackEndsWithACancellation()
        {
            Assert.That(
                PropagateIsTheOverloadWithoutAPolicyUnlessTheCallbackIsCanceled(UniTaskOverloads, ObserveUniTask),
                Is.EqualTo(WaysThroughTheOverloads - WaysTheCallbackIsCanceled),
                "cases");
        }

        [Test]
        public void CatchPolicy_UniTask_Propagate_ACancellationOfTheCallback_CancelsTheTask_TheHandlerDoesNotRun_InEveryOverloadAndInputState()
        {
            // X7 (#78): the cancellation leaves an async UniTask method, as it leaves Map, Bind and Tap. Until the method has
            // suspended, UniTask replaces the instance by a new one with the same token; after a suspension it keeps it.
            var cases = PropagateCancelsTheTask(UniTaskOverloads, ObserveUniTask, (run, thrown) =>
            {
                if (run.Suspended) Assert.That(run.Outcome.Exception, Is.SameAs(thrown), run.Name + ": expected the thrown instance (X7, #78)");
                else UniTaskRules.IsANewInstanceWithTheSameToken(run.Outcome.Exception, thrown, run.Name);
            });

            // Besides the ways of WaysTheCallbackIsCanceled: an asynchronous callback whose task failed with the instance, completed or pending.
            Assert.That(cases, Is.EqualTo(WaysTheCallbackIsCanceled + (4 * 2 * 2) + (4 * 2) + 2), "cases");
        }

        [Test]
        public void CatchPolicy_UniTask_Propagate_AHandlerThatThrows_FaultsTheReturnedTask_InEveryOverloadAndInputState()
        {
            Assert.That(PropagateAHandlerThatThrowsFaultsTheTask(UniTaskOverloads, ObserveUniTask), Is.EqualTo(WaysTheCallbackFaults), "cases");
        }

        [Test]
        public void CatchPolicy_UniTask_MapSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                    "Result.MapSafe(" + policy + ")", AsyncReceivers, Doubled,
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_UniTask_BindSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                UniTaskEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                    "Result.BindSafe(" + policy + ")", SyncReceivers, Bound,
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_UniTask_TapSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                UniTaskEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                    "Result.TapSafe(Action<T>, " + policy + ")", AsyncReceivers,
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy),
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_UniTask_TapSafeWithAParameterlessAction_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                UniTaskEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                    "Result.TapSafe(Action, " + policy + ")", AsyncReceivers,
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy),
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_UniTask_Of_SyncEqualsAsync_ForEveryAsyncModeAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                UniTaskEquivalence.Factory<int, Result<int, string>>(
                    "Result.Of(" + policy + ")", new[] { 42, 0 },
                    func => Result.Of(func, ErrorOf, policy),
                    func => Result.Of(func, ErrorOf, policy));
            }
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        private static Awaitable<Result<int, string>> AwaitableReceiver(PolicyInputs inputs) => AwaitableEquivalence.Task(inputs.Source);

        private static Awaitable<T> AwaitableOf<T>(PolicyInputs inputs, T value) => AwaitableEquivalence.Task(inputs.Callback.Start(value));

        private static Awaitable AwaitableOf(PolicyInputs inputs) => AwaitableEquivalence.Task(inputs.Callback.Start());

        /// <summary>The thirteen Awaitable overloads with a policy, each next to its overload without one.</summary>
        private static readonly PolicyOverload<Awaitable<Result<int, string>>>[] AwaitableOverloads =
        {
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "Result.Of(async func)", PolicyReceiver.None, true,
                i => Result.Of(() => AwaitableOf(i, Doubled(Value)), i.Handler, i.Policy),
                i => Result.Of(() => AwaitableOf(i, Doubled(Value)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "MapSafe(Result, async selector)", PolicyReceiver.Result, true,
                i => i.Receiver.MapSafe(x => AwaitableOf(i, Doubled(x)), i.Handler, i.Policy),
                i => i.Receiver.MapSafe(x => AwaitableOf(i, Doubled(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "MapSafe(Awaitable<Result>, selector)", PolicyReceiver.Task, false,
                i => AwaitableReceiver(i).MapSafe(x => i.Callback.Run(Doubled(x)), i.Handler, i.Policy),
                i => AwaitableReceiver(i).MapSafe(x => i.Callback.Run(Doubled(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "MapSafe(Awaitable<Result>, async selector)", PolicyReceiver.Task, true,
                i => AwaitableReceiver(i).MapSafe(x => AwaitableOf(i, Doubled(x)), i.Handler, i.Policy),
                i => AwaitableReceiver(i).MapSafe(x => AwaitableOf(i, Doubled(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "BindSafe(Result, async binder)", PolicyReceiver.Result, true,
                i => i.Receiver.BindSafe(x => AwaitableOf(i, Bound(x)), i.Handler, i.Policy),
                i => i.Receiver.BindSafe(x => AwaitableOf(i, Bound(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "BindSafe(Awaitable<Result>, binder)", PolicyReceiver.Task, false,
                i => AwaitableReceiver(i).BindSafe(x => i.Callback.Run(Bound(x)), i.Handler, i.Policy),
                i => AwaitableReceiver(i).BindSafe(x => i.Callback.Run(Bound(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "BindSafe(Awaitable<Result>, async binder)", PolicyReceiver.Task, true,
                i => AwaitableReceiver(i).BindSafe(x => AwaitableOf(i, Bound(x)), i.Handler, i.Policy),
                i => AwaitableReceiver(i).BindSafe(x => AwaitableOf(i, Bound(x)), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Result, Func<T, Awaitable>)", PolicyReceiver.Result, true,
                i => i.Receiver.TapSafe(x => AwaitableOf(i), i.Handler, i.Policy),
                i => i.Receiver.TapSafe(x => AwaitableOf(i), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Awaitable<Result>, Action<T>)", PolicyReceiver.Task, false,
                i => AwaitableReceiver(i).TapSafe(x => i.Callback.Run(), i.Handler, i.Policy),
                i => AwaitableReceiver(i).TapSafe(x => i.Callback.Run(), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Awaitable<Result>, Func<T, Awaitable>)", PolicyReceiver.Task, true,
                i => AwaitableReceiver(i).TapSafe(x => AwaitableOf(i), i.Handler, i.Policy),
                i => AwaitableReceiver(i).TapSafe(x => AwaitableOf(i), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Result, Func<Awaitable>)", PolicyReceiver.Result, true,
                i => i.Receiver.TapSafe(() => AwaitableOf(i), i.Handler, i.Policy),
                i => i.Receiver.TapSafe(() => AwaitableOf(i), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Awaitable<Result>, Action)", PolicyReceiver.Task, false,
                i => AwaitableReceiver(i).TapSafe(() => i.Callback.Run(), i.Handler, i.Policy),
                i => AwaitableReceiver(i).TapSafe(() => i.Callback.Run(), i.Handler)),
            new PolicyOverload<Awaitable<Result<int, string>>>(
                "TapSafe(Awaitable<Result>, Func<Awaitable>)", PolicyReceiver.Task, true,
                i => AwaitableReceiver(i).TapSafe(() => AwaitableOf(i), i.Handler, i.Policy),
                i => AwaitableReceiver(i).TapSafe(() => AwaitableOf(i), i.Handler)),
        };

        private static Probe<Result<int, string>> ObserveAwaitable(Func<Awaitable<Result<int, string>>> call) => AwaitableProbe.Observe(call);

        [Test]
        public void CatchPolicy_Awaitable_Include_IsTheOverloadWithoutAPolicy_InEveryOverloadAndInputState()
        {
            Assert.That(AwaitableOverloads.Length, Is.EqualTo(13), "the overloads with a policy");
            Assert.That(IncludeIsTheOverloadWithoutAPolicy(AwaitableOverloads, ObserveAwaitable), Is.EqualTo(WaysThroughTheOverloads), "cases");
        }

        [Test]
        public void CatchPolicy_Awaitable_Propagate_IsTheOverloadWithoutAPolicy_UnlessTheCallbackEndsWithACancellation()
        {
            Assert.That(
                PropagateIsTheOverloadWithoutAPolicyUnlessTheCallbackIsCanceled(AwaitableOverloads, ObserveAwaitable),
                Is.EqualTo(WaysThroughTheOverloads - WaysTheCallbackIsCanceled),
                "cases");
        }

        [Test]
        public void CatchPolicy_Awaitable_Propagate_ACancellationOfTheCallback_CancelsTheTask_TheHandlerDoesNotRun_InEveryOverloadAndInputState()
        {
            // X7 does not apply to Awaitable (#78): an async Awaitable method keeps the exception it ends with, so the
            // cancellation leaves as the instance the callback gave, whether or not the method has suspended.
            var cases = PropagateCancelsTheTask(AwaitableOverloads, ObserveAwaitable, (run, thrown) =>
            {
                Assert.That(run.Outcome.Exception, Is.SameAs(thrown), run.Name + ": expected the thrown instance");
            });

            // Besides the ways of WaysTheCallbackIsCanceled: an asynchronous callback whose task failed with the instance, completed or pending.
            Assert.That(cases, Is.EqualTo(WaysTheCallbackIsCanceled + (4 * 2 * 2) + (4 * 2) + 2), "cases");
        }

        [Test]
        public void CatchPolicy_Awaitable_Propagate_AHandlerThatThrows_FaultsTheReturnedTask_InEveryOverloadAndInputState()
        {
            Assert.That(PropagateAHandlerThatThrowsFaultsTheTask(AwaitableOverloads, ObserveAwaitable), Is.EqualTo(WaysTheCallbackFaults), "cases");
        }

        [Test]
        public void CatchPolicy_Awaitable_MapSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                    "Result.MapSafe(" + policy + ")", AsyncReceivers, Doubled,
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy),
                    (r, f) => r.MapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_Awaitable_BindSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                AwaitableEquivalence.Unary<Result<int, string>, int, Result<int, string>, Result<int, string>>(
                    "Result.BindSafe(" + policy + ")", SyncReceivers, Bound,
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy),
                    (r, f) => r.BindSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_Awaitable_TapSafe_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                AwaitableEquivalence.UnaryAction<Result<int, string>, int, Result<int, string>>(
                    "Result.TapSafe(Action<T>, " + policy + ")", AsyncReceivers,
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy),
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_Awaitable_TapSafeWithAParameterlessAction_SyncEqualsAsync_ForEveryShapeInputStateAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                AwaitableEquivalence.NullaryAction<Result<int, string>, Result<int, string>>(
                    "Result.TapSafe(Action, " + policy + ")", AsyncReceivers,
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy),
                    (r, a) => r.TapSafe(a, ErrorOf, policy),
                    (r, f) => r.TapSafe(f, ErrorOf, policy));
            }
        }

        [Test]
        public void CatchPolicy_Awaitable_Of_SyncEqualsAsync_ForEveryAsyncModeAndPolicy()
        {
            foreach (var each in BothPolicies)
            {
                var policy = each;
                AwaitableEquivalence.Factory<int, Result<int, string>>(
                    "Result.Of(" + policy + ")", new[] { 42, 0 },
                    func => Result.Of(func, ErrorOf, policy),
                    func => Result.Of(func, ErrorOf, policy));
            }
        }
#endif
    }

#if NOPE_UNITASK || NOPE_AWAITABLE
    /// <summary>
    /// The exceptions of one case of the CatchPolicy tables. The runs that a case compares share them, so "the same
    /// instance" can be told from a replacement; every case has its own (#157).
    /// </summary>
    internal sealed class PolicyExceptions
    {
        public PolicyExceptions(CancellationToken callbackToken, CancellationToken sourceToken)
            : this(new InvalidOperationException("callback fault"), new CallbackCanceledException(callbackToken),
                new InvalidOperationException("receiver fault"), new OperationCanceledException(sourceToken))
        {
        }

        private PolicyExceptions(Exception fault, OperationCanceledException cancel, Exception sourceFault, OperationCanceledException sourceCancel)
        {
            Fault = fault;
            Cancel = cancel;
            SourceFault = sourceFault;
            SourceCancel = sourceCancel;
        }

        /// <summary>What the callback throws, or its task fails with, in a fault mode.</summary>
        public Exception Fault { get; }

        /// <summary>What the callback throws in <see cref="AsyncMode.SyncCancel"/>; its token cancels the callback's task in the other cancel modes.</summary>
        public OperationCanceledException Cancel { get; }

        public Exception SourceFault { get; }

        public OperationCanceledException SourceCancel { get; }

        /// <summary>The fault modes carry the cancellation: a callback's task that failed with an OperationCanceledException.</summary>
        public PolicyExceptions WithACancellationAsTheFault() => new PolicyExceptions(Cancel, Cancel, SourceFault, SourceCancel);
    }

    /// <summary>The callback of one call: it counts its invocations and behaves as its mode says.</summary>
    internal sealed class PolicyCallback
    {
        private readonly AsyncMode _mode;
        private readonly Exception _fault;
        private readonly OperationCanceledException _cancel;

        public PolicyCallback(AsyncMode mode, Exception fault, OperationCanceledException cancel)
        {
            _mode = mode;
            _fault = fault;
            _cancel = cancel;
        }

        public int Invocations { get; private set; }

        /// <summary>The task of an asynchronous callback, once the callback has run.</summary>
        public Scripted Task { get; private set; }

        /// <summary>A synchronous callback without a result.</summary>
        public void Run()
        {
            Invocations++;
            if (_mode == AsyncMode.SyncThrow) throw _fault;
            if (_mode == AsyncMode.SyncCancel) throw _cancel;
        }

        /// <summary>A synchronous callback that returns <paramref name="value"/>.</summary>
        public T Run<T>(T value)
        {
            Run();
            return value;
        }

        /// <summary>An asynchronous callback: the flavor turns the scripted task into its task type, and throws there in the two throw modes.</summary>
        public Scripted<T> Start<T>(T value)
        {
            Invocations++;
            var task = new Scripted<T>("callback", _mode, value, _fault, _cancel);
            Task = task;
            return task;
        }

        /// <summary>An asynchronous callback without a result.</summary>
        public ScriptedVoid Start()
        {
            Invocations++;
            var task = new ScriptedVoid("callback", _mode, _fault, _cancel);
            Task = task;
            return task;
        }
    }

    /// <summary>What one call of an asynchronous overload is given.</summary>
    internal sealed class PolicyInputs
    {
        public PolicyInputs(Result<int, string> receiver, Scripted<Result<int, string>> source, PolicyCallback callback, Func<Exception, string> handler, CatchPolicy policy)
        {
            Receiver = receiver;
            Source = source;
            Callback = callback;
            Handler = handler;
            Policy = policy;
        }

        /// <summary>The receiver of an overload with a Result receiver.</summary>
        public Result<int, string> Receiver { get; }

        /// <summary>The receiver of an overload with a task receiver; null for the others.</summary>
        public Scripted<Result<int, string>> Source { get; }

        public PolicyCallback Callback { get; }

        public Func<Exception, string> Handler { get; }

        public CatchPolicy Policy { get; }
    }

    /// <summary>What an asynchronous overload is called on.</summary>
    internal enum PolicyReceiver
    {
        /// <summary>Nothing: Result.Of.</summary>
        None,

        /// <summary>A Result.</summary>
        Result,

        /// <summary>A task of a Result.</summary>
        Task,
    }

    /// <summary>One asynchronous overload with a policy, and its overload without one.</summary>
    internal sealed class PolicyOverload<TTask>
    {
        public PolicyOverload(string name, PolicyReceiver receiver, bool asyncCallback, Func<PolicyInputs, TTask> call, Func<PolicyInputs, TTask> withoutAPolicy)
        {
            Name = name;
            Receiver = receiver;
            AsyncCallback = asyncCallback;
            Call = call;
            WithoutAPolicy = withoutAPolicy;
        }

        public string Name { get; }

        public PolicyReceiver Receiver { get; }

        /// <summary>The receiver is a task of a Result.</summary>
        public bool TaskReceiver => Receiver == PolicyReceiver.Task;

        /// <summary>The callback returns a task.</summary>
        public bool AsyncCallback { get; }

        public Func<PolicyInputs, TTask> Call { get; }

        public Func<PolicyInputs, TTask> WithoutAPolicy { get; }
    }

    /// <summary>One call, driven to its end.</summary>
    internal sealed class PolicyRun
    {
        private readonly PolicyExceptions _exceptions;

        public PolicyRun(string name, PolicyExceptions exceptions)
        {
            Name = name;
            _exceptions = exceptions;
        }

        public string Name { get; }

        public Outcome<Result<int, string>> Outcome { get; set; }

        public PolicyCallback Callback { get; set; }

        public int HandlerCalls { get; set; }

        /// <summary>The last exception the handler received.</summary>
        public Exception Handled { get; set; }

        /// <summary>The call waited for a pending input: its method had suspended when it ended.</summary>
        public bool Suspended { get; set; }

        /// <summary>
        /// Says what an exception is in terms of the case: one of its instances, or a replacement. Two runs of one case
        /// agree when they name their exceptions the same way.
        /// </summary>
        public string Names(Exception exception)
        {
            if (exception == null) return "nothing";
            if (ReferenceEquals(exception, _exceptions.Cancel)) return "the cancellation of the callback";
            if (ReferenceEquals(exception, _exceptions.Fault)) return "the fault of the callback";
            if (ReferenceEquals(exception, _exceptions.SourceFault)) return "the fault of the receiver";
            if (ReferenceEquals(exception, _exceptions.SourceCancel)) return "the cancellation of the receiver";
            if (exception is OperationCanceledException canceled) return "a new " + exception.GetType().Name + " with " + Describe.Token(canceled.CancellationToken);
            return "another " + exception.GetType().Name;
        }
    }
#endif
}
