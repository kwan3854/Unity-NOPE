using System;
using System.Collections.Generic;
#if NOPE_UNITASK || NOPE_AWAITABLE
using System.Reflection;
#endif
using System.Threading;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Contract
{
    /// <summary>
    /// The asynchronous overloads that #82 gives a synchronous fast path for a receiver task that has already completed:
    /// the task-receiver overloads of the tier A operators with a synchronous callback (Result: Map, Bind, Ensure, Tap
    /// with and without the value, MapError, Match, OrElse, Finally, and since #91 TapError, Check and EnsureWith; Maybe:
    /// Map, Bind, Tap, Match, both OrElse, Finally), Bind with an asynchronous binder, MapSafe and BindSafe with an
    /// asynchronous callback, and since #212 and #105 the state-passing overloads of Result's Map, Bind, Ensure, Tap and
    /// Match with a task receiver and a synchronous callback, and Bind's with an asynchronous binder. The tests also run
    /// the state overloads of Map, Ensure, Tap and Match with a task receiver and an asynchronous callback (#105), which are
    /// async methods, as their overloads without a state. Written against 1.6.0's code, before #82 changed it (the
    /// state-passing overloads: against the state overload of the same operator with a plain receiver), so that the fast
    /// path keeps, for every state of the receiver task (completed, pending, faulted,
    /// canceled with and without an exception instance) and of the callback (returns, throws, throws an
    /// OperationCanceledException; for an asynchronous callback, every state of its task):
    /// <list type="bullet">
    /// <item>the outcome of the synchronous operator, "throws" read as "faulted" (A1): an exception of the callback is
    /// observed when the returned task is awaited, never at the call;</item>
    /// <item>the exception instance and type, and for an OperationCanceledException what X7 says (#78): the UniTask flavor
    /// hands out a new instance with the same token until the method has suspended, and the thrown instance after; the
    /// Awaitable flavor keeps the thrown instance;</item>
    /// <item>the callback calls, in the same order and number (S2, A3);</item>
    /// <item>one await of the receiver (A5), and completion within the call exactly when no input was pending (A6).</item>
    /// </list>
    /// The UniTask flavor also checks that the status of a receiver completed with a value is read once, as one await
    /// reads it. That catches an entry that reads the status and then falls back to its core anyway (two reads). It does
    /// not catch an entry that hands every receiver to its core: the core's await reads the status once and completes
    /// within the call. In the .NET build that defines NOPE_SYNC_FAST_PATH, the callback therefore also checks, for a
    /// receiver completed with a value and a callback that returns, that it does not run inside the state machine of a
    /// ...Core method (InCore); without that check a fast path that is never taken would pass every other
    /// check. The Unity runs do not compile it: IL2CPP does not keep those stack frames reliably.
    /// The fast path is compiled only for Unity's Mono and IL2CPP and for the .NET build that coverage and mutation
    /// testing measure; CoreCLR compiles the async methods as they were before #82, with 1.6.0's behaviour. Both shapes
    /// pass the tests above (tests/NOPE.Tests and tests/NOPE.Tests.NoFastPath), and SyncFastPath_* checks which shape
    /// the build has.
    /// The state overloads (#105, #212) are entries of a shared core since #238: a method that is not async builds a step
    /// and hands it, with the receiver, to one async method of AsyncCoreUniTask or AsyncCoreAwaitable, which awaits the
    /// receiver once. An entry that has #82's fast path holds it in its own body, in front of that call, and has no core of
    /// its own; for a synchronous callback InCore looks for the state machine of a shared core as well.
    /// </summary>
    public sealed class ReceiverStateTests
    {
        private static readonly Result<int, string>[] Results =
        {
            Result<int, string>.Success(3),
            Result<int, string>.Success(-1),
            Result<int, string>.Failure("e1"),
            default,
        };

        private static readonly Maybe<int>[] Maybes = { Maybe<int>.From(3), Maybe<int>.From(-1), Maybe<int>.None };

        private static Result<int, string> Binder(int x) =>
            x > 0 ? Result<int, string>.Success(x * 2 + 1) : Result<int, string>.Failure("bound " + x);

        private static Maybe<int> MaybeBinder(int x) => x > 0 ? Maybe<int>.From(x * 2 + 1) : Maybe<int>.None;

        private static Result<string, string> Checker(int x) =>
            x > 0 ? Result<string, string>.Success("checked " + x) : Result<string, string>.Failure("not positive: " + x);

        private static readonly Result<int, string> Fallback = Result<int, string>.Success(9);

        /// <summary>What a Safe handler makes of an exception: the same text for an instance and its X7 replacement.</summary>
        private static string Handled(Exception exception) =>
            exception is OperationCanceledException ? "handled a cancellation" : "handled " + exception.Message;

#if NOPE_UNITASK || NOPE_AWAITABLE
        /// <summary>
        /// The private ...Core methods whose receiver is a task of the given type (UniTask&lt;&gt; or Awaitable&lt;&gt;), in
        /// every static class of NOPE.Runtime: the generator counts @fastpath in every template, whatever class its file
        /// declares (MaybeWhereExtensions, MaybeUtilExtensions...), and a tool test keeps FastPathOverloads equal to that
        /// count. Where the fast path is compiled, each overload that has one is a non-async entry and a core that holds
        /// the async method as it was before #82; elsewhere the overload is that async method and has no core. An entry
        /// of a shared core (#238) has no core of its own in either build: see SharedCoreEntries.
        /// </summary>
        private static int CoresWithReceiver(Type openTaskType)
        {
            var count = 0;
            foreach (var type in typeof(ResultExtensions).Assembly.GetTypes())
            {
                if (!type.IsAbstract || !type.IsSealed) continue; // static classes only
                foreach (var method in type.GetMethods(BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (!method.Name.EndsWith("Core", StringComparison.Ordinal)) continue;
                    var parameters = method.GetParameters();
                    if (parameters.Length == 0) continue;
                    var receiver = parameters[0].ParameterType;
                    if (receiver.IsGenericType && receiver.GetGenericTypeDefinition() == openTaskType) count++;
                }
            }

            return count;
        }
#endif

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        private static readonly Flavor UniTaskFlavor = new Flavor("UniTask", true);

        [Test]
        public void ReceiverStates_UniTask_SyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue82()
        {
            var failures = new Failures();

            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Map(UniTask<Result>, selector)", Results, failures,
                (r, c) => r.Map(x => c.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(x => c.Call("selector", x, x * 2 + 1)));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Bind(UniTask<Result>, binder)", Results, failures,
                (r, c) => r.Bind(x => c.Call("binder", x, Binder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, Binder(x))));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Ensure(UniTask<Result>, predicate, error)", Results, failures,
                (r, c) => r.Ensure(x => c.Call("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(x => c.Call("predicate", x, x > 0), "ensured"));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Tap(UniTask<Result>, Action<T>)", Results, failures,
                (r, c) => r.Tap(x => c.Act("action", x)),
                (t, c) => t.Tap(x => c.Act("action", x)));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Tap(UniTask<Result>, Action)", Results, failures,
                (r, c) => r.Tap(() => c.Act("action")),
                (t, c) => t.Tap(() => c.Act("action")));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.TapError(UniTask<Result>, Action<E>)", Results, failures,
                (r, c) => r.TapError(e => c.Act("action", e)),
                (t, c) => t.TapError(e => c.Act("action", e)));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Check(UniTask<Result>, binder)", Results, failures,
                (r, c) => r.Check(x => c.Call("binder", x, Binder(x))),
                (t, c) => t.Check(x => c.Call("binder", x, Binder(x))));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.EnsureWith(UniTask<Result>, predicate, errorFactory)", Results, failures,
                (r, c) => r.EnsureWith(x => c.Call("predicate", x, x > 0), x => c.Call("errorFactory", x, "ensured " + x)),
                (t, c) => t.EnsureWith(x => c.Call("predicate", x, x > 0), x => c.Call("errorFactory", x, "ensured " + x)));
            // The same overload with a predicate that never throws, so that errorFactory is the callback that returns,
            // throws or cancels (for Success(-1), which fails the predicate).
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.EnsureWith(UniTask<Result>, predicate, errorFactory), the states of errorFactory", Results, failures,
                (r, c) => r.EnsureWith(x => x > 0, x => c.Call("errorFactory", x, "ensured " + x)),
                (t, c) => t.EnsureWith(x => x > 0, x => c.Call("errorFactory", x, "ensured " + x)));
            UniTaskSync<Result<int, string>, Result<int, int>>("Result.MapError(UniTask<Result>, errorSelector)", Results, failures,
                (r, c) => r.MapError(e => c.Call("errorSelector", e, e == null ? -2 : e.Length)),
                (t, c) => t.MapError(e => c.Call("errorSelector", e, e == null ? -2 : e.Length)));
            UniTaskSync<Result<int, string>, int>("Result.Match(UniTask<Result>, onSuccess, onFailure)", Results, failures,
                (r, c) => r.Match(x => c.Call("onSuccess", x, x * 10), e => c.Call("onFailure", e, -1)),
                (t, c) => t.Match(x => c.Call("onSuccess", x, x * 10), e => c.Call("onFailure", e, -1)));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.OrElse(UniTask<Result>, fallback)", Results, failures,
                (r, c) => r.OrElse(() => c.Call("fallback", Result<int, string>.Success(7))),
                (t, c) => t.OrElse(() => c.Call("fallback", Result<int, string>.Success(7))));
            UniTaskSync<Result<int, string>, string>("Result.Finally(UniTask<Result>, finalFunc)", Results, failures,
                (r, c) => r.Finally(x => c.Call("finalFunc", x, x.IsSuccess ? "ok" : "failed")),
                (t, c) => t.Finally(x => c.Call("finalFunc", x, x.IsSuccess ? "ok" : "failed")));

            UniTaskSync<Maybe<int>, Maybe<int>>("Maybe.Map(UniTask<Maybe>, selector)", Maybes, failures,
                (m, c) => m.Map(x => c.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(x => c.Call("selector", x, x * 2 + 1)));
            UniTaskSync<Maybe<int>, Maybe<int>>("Maybe.Bind(UniTask<Maybe>, binder)", Maybes, failures,
                (m, c) => m.Bind(x => c.Call("binder", x, MaybeBinder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, MaybeBinder(x))));
            UniTaskSync<Maybe<int>, Maybe<int>>("Maybe.Tap(UniTask<Maybe>, action)", Maybes, failures,
                (m, c) => m.Tap(x => c.Act("action", x)),
                (t, c) => t.Tap(x => c.Act("action", x)));
            UniTaskSync<Maybe<int>, int>("Maybe.Match(UniTask<Maybe>, onValue, onNone)", Maybes, failures,
                (m, c) => m.Match(x => c.Call("onValue", x, x * 10), () => c.Call("onNone", -1)),
                (t, c) => t.Match(x => c.Call("onValue", x, x * 10), () => c.Call("onNone", -1)));
            UniTaskSync<Maybe<int>, Maybe<int>>("Maybe.OrElse(UniTask<Maybe>, Func<Maybe>)", Maybes, failures,
                (m, c) => m.OrElse(() => c.Call("fallback", Maybe<int>.From(7))),
                (t, c) => t.OrElse(() => c.Call("fallback", Maybe<int>.From(7))));
            UniTaskSync<Maybe<int>, Result<int, string>>("Maybe.OrElse(UniTask<Maybe>, Func<Result>)", Maybes, failures,
                (m, c) => m.OrElse(() => c.Call("fallback", Result<int, string>.Failure("none"))),
                (t, c) => t.OrElse(() => c.Call("fallback", Result<int, string>.Failure("none"))));
            UniTaskSync<Maybe<int>, Maybe<int>>("Maybe.Finally(UniTask<Maybe>, finalAction)", Maybes, failures,
                (m, c) => m.Finally(x => c.Act("finalAction", x)),
                (t, c) => t.Finally(x => c.Act("finalAction", x)));

            failures.AssertNone("task receivers with a synchronous callback, UniTask");
        }

        [Test]
        public void ReceiverStates_UniTask_AsyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue82()
        {
            var failures = new Failures();

            UniTaskAsync<Result<int, string>, Result<int, string>>("Result.Bind(UniTask<Result>, async binder)", false, failures,
                (r, c) => r.Bind(x => c.CallSync("binder", x, Binder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, Binder(x))));
            UniTaskAsync<int, Result<int, string>>("Result.MapSafe(UniTask<Result>, async selector, errorHandler)", true, failures,
                (r, c) => r.MapSafe(x => c.CallSync("selector", x, x * 2 + 1), c.Handler),
                (t, c) => t.MapSafe(x => c.Call("selector", x, x * 2 + 1), c.Handler));
            UniTaskAsync<Result<int, string>, Result<int, string>>("Result.BindSafe(UniTask<Result>, async binder, errorHandler)", true, failures,
                (r, c) => r.BindSafe(x => c.CallSync("binder", x, Binder(x)), c.Handler),
                (t, c) => t.BindSafe(x => c.Call("binder", x, Binder(x)), c.Handler));

            failures.AssertNone("task receivers with an asynchronous callback, UniTask");
        }

        /// <summary>
        /// The state overloads of Map, Bind, Ensure, Tap and Match with a task receiver (#105, #212): the callback is the
        /// state, and a static lambda reaches it through its last argument, so a state that is not passed, or passed as
        /// default, fails every case. The synchronous reference is the state overload with a plain receiver.
        /// </summary>
        [Test]
        public void ReceiverStates_UniTask_StateOverloads_SyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue212()
        {
            var failures = new Failures();

            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Map(UniTask<Result>, state, selector)", Results, failures,
                (r, c) => r.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Bind(UniTask<Result>, state, binder)", Results, failures,
                (r, c) => r.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))),
                (t, c) => t.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Ensure(UniTask<Result>, state, predicate, error)", Results, failures,
                (r, c) => r.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"));
            UniTaskSync<Result<int, string>, Result<int, string>>("Result.Tap(UniTask<Result>, state, action)", Results, failures,
                (r, c) => r.Tap(c, static (x, cb) => cb.Act("action", x)),
                (t, c) => t.Tap(c, static (x, cb) => cb.Act("action", x)));
            UniTaskSync<Result<int, string>, int>("Result.Match(UniTask<Result>, state, onSuccess, onFailure)", Results, failures,
                (r, c) => r.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)),
                (t, c) => t.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)));

            failures.AssertNone("task receivers with a state and a synchronous callback, UniTask");
        }

        /// <summary>
        /// The state overloads of Map, Bind, Ensure, Tap and Match with a task receiver and an asynchronous callback (#105),
        /// as above. With UniTask, Bind has #82's fast path of Bind(UniTask&lt;Result&gt;, asyncBinder): it returns its
        /// binder's task while that is pending, and the reads of the receiver's status show that its entry took it. Map, Ensure, Tap
        /// and Match have no fast path, as their overloads without a state: their callback runs in the shared core (#238).
        /// </summary>
        [Test]
        public void ReceiverStates_UniTask_StateOverloads_AsyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue105()
        {
            var failures = new Failures();

            UniTaskAsync<int, Result<int, string>>("Result.Map(UniTask<Result>, state, async selector)", false, failures,
                (r, c) => r.Map(c, static (x, cb) => cb.CallSync("selector", x, x * 2 + 1)),
                (t, c) => t.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)));
            UniTaskAsync<Result<int, string>, Result<int, string>>("Result.Bind(UniTask<Result>, state, async binder)", false, failures,
                (r, c) => r.Bind(c, static (x, cb) => cb.CallSync("binder", x, Binder(x))),
                (t, c) => t.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))));
            UniTaskAsync<bool, Result<int, string>>("Result.Ensure(UniTask<Result>, state, async predicate, error)", false, failures,
                (r, c) => r.Ensure(c, static (x, cb) => cb.CallSync("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"));
            UniTaskAsyncAction<Result<int, string>>("Result.Tap(UniTask<Result>, state, async action)", failures,
                (r, c) => r.Tap(c, static (x, cb) => cb.CallSync("action", x, 0)),
                (t, c) => t.Tap(c, static (x, cb) => cb.Call("action", x, 0)));
            UniTaskAsync<int, int>("Result.Match(UniTask<Result>, state, async onSuccess, async onFailure)", false, failures,
                (r, c) => r.Match(c, static (x, cb) => cb.CallSync("onSuccess", x, x * 10), static (e, cb) => cb.CallSync("onFailure", e, -1)),
                (t, c) => t.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)));

            failures.AssertNone("task receivers with a state and an asynchronous callback, UniTask");
        }

        /// <summary>
        /// The state overloads of OrElse, TapError and Check with a task receiver and an asynchronous callback (#238), as
        /// above. Each is an entry of the shared core, without a fast path: the receiver and the callback's task are
        /// awaited once each, and the callback runs only on the path that needs it (a failure for OrElse and TapError).
        /// </summary>
        [Test]
        public void ReceiverStates_UniTask_StateOverloads_AsyncCallbacks_OfOrElseTapErrorAndCheck_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue238()
        {
            var failures = new Failures();

            UniTaskAsync<Result<int, string>, Result<int, string>>("Result.OrElse(UniTask<Result>, state, async fallback)", false, failures,
                (r, c) => r.OrElse(c, static cb => cb.CallSync("fallback", "no argument", Fallback)),
                (t, c) => t.OrElse(c, static cb => cb.Call("fallback", "no argument", Fallback)));
            UniTaskAsyncAction<Result<int, string>>("Result.TapError(UniTask<Result>, state, async action)", failures,
                (r, c) => r.TapError(c, static (e, cb) => cb.CallSync("action", e, 0)),
                (t, c) => t.TapError(c, static (e, cb) => cb.Call("action", e, 0)));
            UniTaskAsync<Result<string, string>, Result<int, string>>("Result.Check(UniTask<Result>, state, async binder)", false, failures,
                (r, c) => r.Check(c, static (x, cb) => cb.CallSync("binder", x, Checker(x))),
                (t, c) => t.Check(c, static (x, cb) => cb.Call("binder", x, Checker(x))));

            failures.AssertNone("task receivers with a state and an asynchronous callback of OrElse, TapError and Check, UniTask");
        }

        [Test]
        public void CompletedReceiver_UniTask_AThrowingCallback_FaultsTheReturnedTask_AndDoesNotThrowAtTheCall_Issue82()
        {
            var thrown = new InvalidOperationException("thrown by the callback");
            var handlerFault = new InvalidOperationException("thrown by the handler");
            Func<int, int> selector = x => throw thrown;
            Action<int> action = x => throw thrown;
            Func<int, UniTask<Result<int, string>>> asyncBinder = x => throw thrown;
            Func<int, UniTask<int>> asyncSelector = x => throw thrown;

            FaultsUniTask(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(3)).Map(selector), thrown, "Result.Map");
            FaultsUniTask(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(3)).Tap(action), thrown, "Result.Tap");
            FaultsUniTask(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(3)).Map(selector), thrown, "Maybe.Map");
            FaultsUniTask(() => UniTask.FromResult(Result<int, string>.Success(3)).Map(selector), thrown, "Result.Map on UniTask.FromResult");
            FaultsUniTask(() => UniTask.FromResult(Result<int, string>.Success(3)).Bind(asyncBinder), thrown, "Result.Bind with an async binder, on UniTask.FromResult");
            FaultsUniTask(() => UniTask.FromResult(Result<int, string>.Success(3)).MapSafe(asyncSelector, e => throw handlerFault), handlerFault,
                "Result.MapSafe with an async selector and a throwing handler, on UniTask.FromResult");
        }

        private static void FaultsUniTask<T>(Func<UniTask<T>> call, Exception thrown, string overload)
        {
            var probe = UniTaskProbe.Observe(call);

            Assert.That(probe.Outcome.Kind, Is.Not.EqualTo(OutcomeKind.Threw), overload + ": threw at the call (A1, #58)");
            Assert.That(probe.CompletedSynchronously, Is.True, overload + ": the receiver was completed (A6)");
            Expect.Equal(probe.Outcome, Outcome<T>.Faulted(thrown), overload);
        }

        /// <summary>
        /// The overloads with a fast path: those of the ReceiverStates_UniTask tests above except the state overloads of Map,
        /// Ensure, Tap and Match with an asynchronous callback, and the @fastpath lines of dotnet/tools/AsyncOverloads/Templates
        /// (a tool test compares the two).
        /// </summary>
        private const int FastPathOverloads = 28;

        /// <summary>
        /// How many of the 28 are entries of a shared core (#238): the state overloads of Map, Bind, Ensure, Tap and Match
        /// with a task receiver and a synchronous callback, and Bind's with an asynchronous binder. Their fast path is
        /// inside the entry's body, and the shared core takes the place of a core of their own. The @fastpath lines in
        /// front of a method that is not async are as many (a tool test compares the two).
        /// </summary>
        private const int SharedCoreEntries = 6;

        /// <summary>
        /// Which shape of the 28 overloads this build has (#82). ENABLE_MONO or ENABLE_IL2CPP (Unity's Mono and IL2CPP) or
        /// NOPE_SYNC_FAST_PATH (tests/NOPE.Tests) compile the fast path: an entry and a private core each, except the
        /// entries of a shared core. Without them,
        /// as on CoreCLR (tests/NOPE.Tests.NoFastPath, Unity 7's ENABLE_CORECLR), each overload is the async method as it
        /// was before #82, and there is no core. Unity before Unity 7 runs NOPE on Mono or IL2CPP only, so there one of those two
        /// defines is required: without it the fast path would be gone with every other test still passing.
        /// <para>
        /// The entries of a shared core (#238) have no core of their own to count. A receiver that is still pending tells
        /// their two shapes apart, in Unity as well: where the fast path is compiled the entry reads the status once and
        /// the await of the shared core reads it again; elsewhere the await alone reads it. (A completed receiver cannot
        /// tell: both shapes read its status once and complete within the call.)
        /// </para>
        /// </summary>
        [Test]
        public void SyncFastPath_UniTask_ExistsExactlyInTheBuildsThatSelectIt_Issue82()
        {
#if !(ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH) && UNITY_5_3_OR_NEWER && !UNITY_7000_0_OR_NEWER
            Assert.Fail("Unity before Unity 7 runs NOPE on Mono or IL2CPP, but this build defines neither ENABLE_MONO nor ENABLE_IL2CPP, so the fast path of #82 is not compiled");
#endif
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            const int expectedCores = FastPathOverloads - SharedCoreEntries;
            const int expected = 2;
#else
            const int expectedCores = 0;
            const int expected = 1;
#endif
            Assert.That(CoresWithReceiver(typeof(UniTask<>)), Is.EqualTo(expectedCores), "private cores of the UniTask task-receiver overloads");

            var reads = new[]
            {
                PendingStatusReads("Map(UniTask<Result>, state, selector)", t => t.Map(1, static (x, s) => x + s)),
                PendingStatusReads("Bind(UniTask<Result>, state, binder)", t => t.Bind(1, static (x, s) => Result<int, string>.Success(x + s))),
                PendingStatusReads("Ensure(UniTask<Result>, state, predicate, error)", t => t.Ensure(1, static (x, s) => x > s, "ensured")),
                PendingStatusReads("Tap(UniTask<Result>, state, action)", t => t.Tap(1, static (x, s) => { })),
                PendingStatusReads("Match(UniTask<Result>, state, onSuccess, onFailure)", t => t.Match(1, static (x, s) => x + s, static (e, s) => -s)),
                PendingStatusReads("Bind(UniTask<Result>, state, async binder)", t => t.Bind(1, static (x, s) => UniTask.FromResult(Result<int, string>.Success(x + s)))),
            };

            Assert.That(reads.Length, Is.EqualTo(SharedCoreEntries), "one line for each entry of a shared core that has a fast path");
            foreach (var read in reads)
            {
                Assert.That(read.Value, Is.EqualTo(expected), read.Key + ": reads of the status of a pending receiver");
            }
        }

        private static KeyValuePair<string, int> PendingStatusReads<TOut>(string overload, Func<UniTask<Result<int, string>>, UniTask<TOut>> call)
        {
            var source = new ManualUniTask<Result<int, string>>();
            var probe = UniTaskProbe.Observe(() => call(source.Task));
            var reads = source.StatusReads;
            source.SetResult(Result<int, string>.Success(3));

            Assert.That(probe.IsCompleted, Is.True, overload + ": completes with its receiver");
            return new KeyValuePair<string, int>(overload, reads);
        }

        private static void UniTaskSync<TSrc, TOut>(
            string overload,
            TSrc[] receivers,
            Failures failures,
            Func<TSrc, Callback, TOut> sync,
            Func<UniTask<TSrc>, Callback, UniTask<TOut>> async)
        {
            Matrix.SyncCallback(UniTaskFlavor, overload, receivers, failures, sync,
                () => new ManualUniTask<TSrc>(),
                (source, callback) => UniTaskProbe.Observe(() => async(((ManualUniTask<TSrc>)source).Task, callback)),
                source => ((ManualUniTask<TSrc>)source).StatusReads);
        }

        private static void UniTaskAsync<TCb, TOut>(
            string overload,
            bool safe,
            Failures failures,
            Func<Result<int, string>, AsyncCallback<UniTask<TCb>, TCb>, TOut> sync,
            Func<UniTask<Result<int, string>>, AsyncCallback<UniTask<TCb>, TCb>, UniTask<TOut>> async)
        {
            Matrix.AsyncCallback<UniTask<TCb>, TCb, TOut>(UniTaskFlavor, overload, safe, Results, failures,
                (mode, fault, cancel) => new AsyncCallback<UniTask<TCb>, TCb>(mode, fault, cancel, () => new ManualUniTask<TCb>(), source => ((ManualUniTask<TCb>)source).Task),
                sync,
                () => new ManualUniTask<Result<int, string>>(),
                (source, callback) => UniTaskProbe.Observe(() => async(((ManualUniTask<Result<int, string>>)source).Task, callback)),
                source => ((ManualUniTask<Result<int, string>>)source).StatusReads);
        }

        /// <summary>As <see cref="UniTaskAsync{TCb, TOut}"/>, for a callback that returns a UniTask without a result.</summary>
        private static void UniTaskAsyncAction<TOut>(
            string overload,
            Failures failures,
            Func<Result<int, string>, AsyncCallback<UniTask, int>, TOut> sync,
            Func<UniTask<Result<int, string>>, AsyncCallback<UniTask, int>, UniTask<TOut>> async)
        {
            Matrix.AsyncCallback<UniTask, int, TOut>(UniTaskFlavor, overload, false, Results, failures,
                (mode, fault, cancel) => new AsyncCallback<UniTask, int>(mode, fault, cancel, () => new VoidSource(new ManualUniTask()), source => ((ManualUniTask)((VoidSource)source).Inner).Task),
                sync,
                () => new ManualUniTask<Result<int, string>>(),
                (source, callback) => UniTaskProbe.Observe(() => async(((ManualUniTask<Result<int, string>>)source).Task, callback)),
                source => ((ManualUniTask<Result<int, string>>)source).StatusReads);
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        private static readonly Flavor AwaitableFlavor = new Flavor("Awaitable", false);

        [Test]
        public void ReceiverStates_Awaitable_SyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue82()
        {
            var failures = new Failures();

            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Map(Awaitable<Result>, selector)", Results, failures,
                (r, c) => r.Map(x => c.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(x => c.Call("selector", x, x * 2 + 1)));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Bind(Awaitable<Result>, binder)", Results, failures,
                (r, c) => r.Bind(x => c.Call("binder", x, Binder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, Binder(x))));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Ensure(Awaitable<Result>, predicate, error)", Results, failures,
                (r, c) => r.Ensure(x => c.Call("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(x => c.Call("predicate", x, x > 0), "ensured"));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Tap(Awaitable<Result>, Action<T>)", Results, failures,
                (r, c) => r.Tap(x => c.Act("action", x)),
                (t, c) => t.Tap(x => c.Act("action", x)));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Tap(Awaitable<Result>, Action)", Results, failures,
                (r, c) => r.Tap(() => c.Act("action")),
                (t, c) => t.Tap(() => c.Act("action")));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.TapError(Awaitable<Result>, Action<E>)", Results, failures,
                (r, c) => r.TapError(e => c.Act("action", e)),
                (t, c) => t.TapError(e => c.Act("action", e)));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Check(Awaitable<Result>, binder)", Results, failures,
                (r, c) => r.Check(x => c.Call("binder", x, Binder(x))),
                (t, c) => t.Check(x => c.Call("binder", x, Binder(x))));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.EnsureWith(Awaitable<Result>, predicate, errorFactory)", Results, failures,
                (r, c) => r.EnsureWith(x => c.Call("predicate", x, x > 0), x => c.Call("errorFactory", x, "ensured " + x)),
                (t, c) => t.EnsureWith(x => c.Call("predicate", x, x > 0), x => c.Call("errorFactory", x, "ensured " + x)));
            // The same overload with a predicate that never throws, so that errorFactory is the callback that returns,
            // throws or cancels (for Success(-1), which fails the predicate).
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.EnsureWith(Awaitable<Result>, predicate, errorFactory), the states of errorFactory", Results, failures,
                (r, c) => r.EnsureWith(x => x > 0, x => c.Call("errorFactory", x, "ensured " + x)),
                (t, c) => t.EnsureWith(x => x > 0, x => c.Call("errorFactory", x, "ensured " + x)));
            AwaitableSync<Result<int, string>, Result<int, int>>("Result.MapError(Awaitable<Result>, errorSelector)", Results, failures,
                (r, c) => r.MapError(e => c.Call("errorSelector", e, e == null ? -2 : e.Length)),
                (t, c) => t.MapError(e => c.Call("errorSelector", e, e == null ? -2 : e.Length)));
            AwaitableSync<Result<int, string>, int>("Result.Match(Awaitable<Result>, onSuccess, onFailure)", Results, failures,
                (r, c) => r.Match(x => c.Call("onSuccess", x, x * 10), e => c.Call("onFailure", e, -1)),
                (t, c) => t.Match(x => c.Call("onSuccess", x, x * 10), e => c.Call("onFailure", e, -1)));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.OrElse(Awaitable<Result>, fallback)", Results, failures,
                (r, c) => r.OrElse(() => c.Call("fallback", Result<int, string>.Success(7))),
                (t, c) => t.OrElse(() => c.Call("fallback", Result<int, string>.Success(7))));
            AwaitableSync<Result<int, string>, string>("Result.Finally(Awaitable<Result>, finalFunc)", Results, failures,
                (r, c) => r.Finally(x => c.Call("finalFunc", x, x.IsSuccess ? "ok" : "failed")),
                (t, c) => t.Finally(x => c.Call("finalFunc", x, x.IsSuccess ? "ok" : "failed")));

            AwaitableSync<Maybe<int>, Maybe<int>>("Maybe.Map(Awaitable<Maybe>, selector)", Maybes, failures,
                (m, c) => m.Map(x => c.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(x => c.Call("selector", x, x * 2 + 1)));
            AwaitableSync<Maybe<int>, Maybe<int>>("Maybe.Bind(Awaitable<Maybe>, binder)", Maybes, failures,
                (m, c) => m.Bind(x => c.Call("binder", x, MaybeBinder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, MaybeBinder(x))));
            AwaitableSync<Maybe<int>, Maybe<int>>("Maybe.Tap(Awaitable<Maybe>, action)", Maybes, failures,
                (m, c) => m.Tap(x => c.Act("action", x)),
                (t, c) => t.Tap(x => c.Act("action", x)));
            AwaitableSync<Maybe<int>, int>("Maybe.Match(Awaitable<Maybe>, onValue, onNone)", Maybes, failures,
                (m, c) => m.Match(x => c.Call("onValue", x, x * 10), () => c.Call("onNone", -1)),
                (t, c) => t.Match(x => c.Call("onValue", x, x * 10), () => c.Call("onNone", -1)));
            AwaitableSync<Maybe<int>, Maybe<int>>("Maybe.OrElse(Awaitable<Maybe>, Func<Maybe>)", Maybes, failures,
                (m, c) => m.OrElse(() => c.Call("fallback", Maybe<int>.From(7))),
                (t, c) => t.OrElse(() => c.Call("fallback", Maybe<int>.From(7))));
            AwaitableSync<Maybe<int>, Result<int, string>>("Maybe.OrElse(Awaitable<Maybe>, Func<Result>)", Maybes, failures,
                (m, c) => m.OrElse(() => c.Call("fallback", Result<int, string>.Failure("none"))),
                (t, c) => t.OrElse(() => c.Call("fallback", Result<int, string>.Failure("none"))));
            AwaitableSync<Maybe<int>, Maybe<int>>("Maybe.Finally(Awaitable<Maybe>, finalAction)", Maybes, failures,
                (m, c) => m.Finally(x => c.Act("finalAction", x)),
                (t, c) => t.Finally(x => c.Act("finalAction", x)));

            failures.AssertNone("task receivers with a synchronous callback, Awaitable");
        }

        [Test]
        public void ReceiverStates_Awaitable_AsyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue82()
        {
            var failures = new Failures();

            AwaitableAsync<Result<int, string>, Result<int, string>>("Result.Bind(Awaitable<Result>, async binder)", false, failures,
                (r, c) => r.Bind(x => c.CallSync("binder", x, Binder(x))),
                (t, c) => t.Bind(x => c.Call("binder", x, Binder(x))));
            AwaitableAsync<int, Result<int, string>>("Result.MapSafe(Awaitable<Result>, async selector, errorHandler)", true, failures,
                (r, c) => r.MapSafe(x => c.CallSync("selector", x, x * 2 + 1), c.Handler),
                (t, c) => t.MapSafe(x => c.Call("selector", x, x * 2 + 1), c.Handler));
            AwaitableAsync<Result<int, string>, Result<int, string>>("Result.BindSafe(Awaitable<Result>, async binder, errorHandler)", true, failures,
                (r, c) => r.BindSafe(x => c.CallSync("binder", x, Binder(x)), c.Handler),
                (t, c) => t.BindSafe(x => c.Call("binder", x, Binder(x)), c.Handler));

            failures.AssertNone("task receivers with an asynchronous callback, Awaitable");
        }

        /// <summary>
        /// The state overloads of Map, Bind, Ensure, Tap and Match with a task receiver (#105, #212): the callback is the
        /// state, and a static lambda reaches it through its last argument, so a state that is not passed, or passed as
        /// default, fails every case. The synchronous reference is the state overload with a plain receiver.
        /// </summary>
        [Test]
        public void ReceiverStates_Awaitable_StateOverloads_SyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue212()
        {
            var failures = new Failures();

            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Map(Awaitable<Result>, state, selector)", Results, failures,
                (r, c) => r.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)),
                (t, c) => t.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Bind(Awaitable<Result>, state, binder)", Results, failures,
                (r, c) => r.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))),
                (t, c) => t.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Ensure(Awaitable<Result>, state, predicate, error)", Results, failures,
                (r, c) => r.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"));
            AwaitableSync<Result<int, string>, Result<int, string>>("Result.Tap(Awaitable<Result>, state, action)", Results, failures,
                (r, c) => r.Tap(c, static (x, cb) => cb.Act("action", x)),
                (t, c) => t.Tap(c, static (x, cb) => cb.Act("action", x)));
            AwaitableSync<Result<int, string>, int>("Result.Match(Awaitable<Result>, state, onSuccess, onFailure)", Results, failures,
                (r, c) => r.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)),
                (t, c) => t.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)));

            failures.AssertNone("task receivers with a state and a synchronous callback, Awaitable");
        }

        /// <summary>
        /// The state overloads of Map, Bind, Ensure, Tap and Match with a task receiver and an asynchronous callback (#105),
        /// as above: async methods, with the receiver and the callback awaited once each.
        /// </summary>
        [Test]
        public void ReceiverStates_Awaitable_StateOverloads_AsyncCallbacks_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue105()
        {
            var failures = new Failures();

            AwaitableAsync<int, Result<int, string>>("Result.Map(Awaitable<Result>, state, async selector)", false, failures,
                (r, c) => r.Map(c, static (x, cb) => cb.CallSync("selector", x, x * 2 + 1)),
                (t, c) => t.Map(c, static (x, cb) => cb.Call("selector", x, x * 2 + 1)));
            AwaitableAsync<Result<int, string>, Result<int, string>>("Result.Bind(Awaitable<Result>, state, async binder)", false, failures,
                (r, c) => r.Bind(c, static (x, cb) => cb.CallSync("binder", x, Binder(x))),
                (t, c) => t.Bind(c, static (x, cb) => cb.Call("binder", x, Binder(x))));
            AwaitableAsync<bool, Result<int, string>>("Result.Ensure(Awaitable<Result>, state, async predicate, error)", false, failures,
                (r, c) => r.Ensure(c, static (x, cb) => cb.CallSync("predicate", x, x > 0), "ensured"),
                (t, c) => t.Ensure(c, static (x, cb) => cb.Call("predicate", x, x > 0), "ensured"));
            AwaitableAsyncAction<Result<int, string>>("Result.Tap(Awaitable<Result>, state, async action)", failures,
                (r, c) => r.Tap(c, static (x, cb) => cb.CallSync("action", x, 0)),
                (t, c) => t.Tap(c, static (x, cb) => cb.Call("action", x, 0)));
            AwaitableAsync<int, int>("Result.Match(Awaitable<Result>, state, async onSuccess, async onFailure)", false, failures,
                (r, c) => r.Match(c, static (x, cb) => cb.CallSync("onSuccess", x, x * 10), static (e, cb) => cb.CallSync("onFailure", e, -1)),
                (t, c) => t.Match(c, static (x, cb) => cb.Call("onSuccess", x, x * 10), static (e, cb) => cb.Call("onFailure", e, -1)));

            failures.AssertNone("task receivers with a state and an asynchronous callback, Awaitable");
        }

        /// <summary>
        /// The state overloads of OrElse, TapError and Check with a task receiver and an asynchronous callback (#238), as
        /// above. Each is an entry of the shared core, without a fast path: the receiver and the callback's task are
        /// awaited once each, and the callback runs only on the path that needs it (a failure for OrElse and TapError).
        /// </summary>
        [Test]
        public void ReceiverStates_Awaitable_StateOverloads_AsyncCallbacks_OfOrElseTapErrorAndCheck_KeepTheOutcomeTheInstanceTheCallsAndTheAwaits_Issue238()
        {
            var failures = new Failures();

            AwaitableAsync<Result<int, string>, Result<int, string>>("Result.OrElse(Awaitable<Result>, state, async fallback)", false, failures,
                (r, c) => r.OrElse(c, static cb => cb.CallSync("fallback", "no argument", Fallback)),
                (t, c) => t.OrElse(c, static cb => cb.Call("fallback", "no argument", Fallback)));
            AwaitableAsyncAction<Result<int, string>>("Result.TapError(Awaitable<Result>, state, async action)", failures,
                (r, c) => r.TapError(c, static (e, cb) => cb.CallSync("action", e, 0)),
                (t, c) => t.TapError(c, static (e, cb) => cb.Call("action", e, 0)));
            AwaitableAsync<Result<string, string>, Result<int, string>>("Result.Check(Awaitable<Result>, state, async binder)", false, failures,
                (r, c) => r.Check(c, static (x, cb) => cb.CallSync("binder", x, Checker(x))),
                (t, c) => t.Check(c, static (x, cb) => cb.Call("binder", x, Checker(x))));

            failures.AssertNone("task receivers with a state and an asynchronous callback of OrElse, TapError and Check, Awaitable");
        }

        [Test]
        public void CompletedReceiver_Awaitable_AThrowingCallback_FaultsTheReturnedTask_AndDoesNotThrowAtTheCall_Issue82()
        {
            var thrown = new InvalidOperationException("thrown by the callback");
            var handlerFault = new InvalidOperationException("thrown by the handler");
            Func<int, int> selector = x => throw thrown;
            Action<int> action = x => throw thrown;
            Func<int, Awaitable<Result<int, string>>> asyncBinder = x => throw thrown;
            Func<int, Awaitable<int>> asyncSelector = x => throw thrown;

            FaultsAwaitable(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(3)).Map(selector), thrown, "Result.Map");
            FaultsAwaitable(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(3)).Tap(action), thrown, "Result.Tap");
            FaultsAwaitable(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(3)).Map(selector), thrown, "Maybe.Map");
            FaultsAwaitable(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(3)).Bind(asyncBinder), thrown, "Result.Bind with an async binder");
            FaultsAwaitable(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(3)).MapSafe(asyncSelector, e => throw handlerFault), handlerFault,
                "Result.MapSafe with an async selector and a throwing handler");
        }

        private static void FaultsAwaitable<T>(Func<Awaitable<T>> call, Exception thrown, string overload)
        {
            var probe = AwaitableProbe.Observe(call);

            Assert.That(probe.Outcome.Kind, Is.Not.EqualTo(OutcomeKind.Threw), overload + ": threw at the call (A1, #58)");
            Assert.That(probe.CompletedSynchronously, Is.True, overload + ": the receiver was completed (A6)");
            Expect.Equal(probe.Outcome, Outcome<T>.Faulted(thrown), overload);
        }

        /// <summary>
        /// The Awaitable overloads have no fast path in any build (#82): an Awaitable has no allocation-free completed task
        /// to return, and in Unity whether one has completed depends on the kind of thread that reads it. So no private
        /// core takes an Awaitable receiver. An entry of a shared core (#238) has none either: the generator writes the
        /// fast path into the UniTask entries only (dotnet/tools/AsyncOverloads/FastPath.cs), and an Awaitable does not
        /// count the reads of its status, so there is nothing to read here as the UniTask test does.
        /// </summary>
        [Test]
        public void SyncFastPath_Awaitable_ExistsExactlyInTheBuildsThatSelectIt_Issue82()
        {
            Assert.That(CoresWithReceiver(typeof(Awaitable<>)), Is.Zero, "private cores of the Awaitable task-receiver overloads");
        }

        private static void AwaitableSync<TSrc, TOut>(
            string overload,
            TSrc[] receivers,
            Failures failures,
            Func<TSrc, Callback, TOut> sync,
            Func<Awaitable<TSrc>, Callback, Awaitable<TOut>> async)
        {
            Matrix.SyncCallback(AwaitableFlavor, overload, receivers, failures, sync,
                () => new ManualAwaitable<TSrc>(),
                (source, callback) => AwaitableProbe.Observe(() => async(((ManualAwaitable<TSrc>)source).Task, callback)),
                null);
        }

        private static void AwaitableAsync<TCb, TOut>(
            string overload,
            bool safe,
            Failures failures,
            Func<Result<int, string>, AsyncCallback<Awaitable<TCb>, TCb>, TOut> sync,
            Func<Awaitable<Result<int, string>>, AsyncCallback<Awaitable<TCb>, TCb>, Awaitable<TOut>> async)
        {
            Matrix.AsyncCallback<Awaitable<TCb>, TCb, TOut>(AwaitableFlavor, overload, safe, Results, failures,
                (mode, fault, cancel) => new AsyncCallback<Awaitable<TCb>, TCb>(mode, fault, cancel, () => new ManualAwaitable<TCb>(), source => ((ManualAwaitable<TCb>)source).Task),
                sync,
                () => new ManualAwaitable<Result<int, string>>(),
                (source, callback) => AwaitableProbe.Observe(() => async(((ManualAwaitable<Result<int, string>>)source).Task, callback)),
                null);
        }

        /// <summary>As <see cref="AwaitableAsync{TCb, TOut}"/>, for a callback that returns an Awaitable without a result.</summary>
        private static void AwaitableAsyncAction<TOut>(
            string overload,
            Failures failures,
            Func<Result<int, string>, AsyncCallback<Awaitable, int>, TOut> sync,
            Func<Awaitable<Result<int, string>>, AsyncCallback<Awaitable, int>, Awaitable<TOut>> async)
        {
            Matrix.AsyncCallback<Awaitable, int, TOut>(AwaitableFlavor, overload, false, Results, failures,
                (mode, fault, cancel) => new AsyncCallback<Awaitable, int>(mode, fault, cancel, () => new VoidSource(new ManualAwaitable()), source => ((ManualAwaitable)((VoidSource)source).Inner).Task),
                sync,
                () => new ManualAwaitable<Result<int, string>>(),
                (source, callback) => AwaitableProbe.Observe(() => async(((ManualAwaitable<Result<int, string>>)source).Task, callback)),
                null);
        }
#endif

        // ---- the driver, shared by the flavors -----------------------------------------------------

        /// <summary>The states of a receiver task. "Cancel" completes it with an OperationCanceledException instance, "CanceledByToken" with a token only.</summary>
        private enum ReceiverState
        {
            CompletedValue,
            PendingValue,
            CompletedFault,
            PendingFault,
            CompletedCancel,
            PendingCancel,
            CompletedCanceledByToken,
            PendingCanceledByToken,
        }

        private static readonly ReceiverState[] ReceiverStates =
        {
            ReceiverState.CompletedValue, ReceiverState.PendingValue,
            ReceiverState.CompletedFault, ReceiverState.PendingFault,
            ReceiverState.CompletedCancel, ReceiverState.PendingCancel,
            ReceiverState.CompletedCanceledByToken, ReceiverState.PendingCanceledByToken,
        };

        private enum CallbackMode
        {
            Returns,
            Throws,
            Cancels,
        }

        private static readonly CallbackMode[] CallbackModes = { CallbackMode.Returns, CallbackMode.Throws, CallbackMode.Cancels };

        private static readonly CancellationToken ReceiverToken = CancelTokens.Create("the receiver's token");

        private static readonly CancellationToken CallbackToken = CancelTokens.Create("the callback's token");

        private sealed class Flavor
        {
            public Flavor(string name, bool newCancellationBeforeSuspension)
            {
                Name = name;
                NewCancellationBeforeSuspension = newCancellationBeforeSuspension;
            }

            public string Name { get; }

            /// <summary>X7: an OperationCanceledException that ends the method before its first suspension comes out as a new instance.</summary>
            public bool NewCancellationBeforeSuspension { get; }
        }

        /// <summary>An OperationCanceledException of a derived type with a message of its own, so that X7's replacement shows.</summary>
        private sealed class ThrownCancellation : OperationCanceledException
        {
            public ThrownCancellation(string message, CancellationToken token)
                : base(message, token)
            {
            }
        }

        /// <summary>A task without a result as an IManualSource&lt;int&gt;, for the matrix of an asynchronous action: SetResult drops the value.</summary>
        private sealed class VoidSource : IManualSource<int>
        {
            public VoidSource(IManualVoidSource inner) => Inner = inner;

            public IManualVoidSource Inner { get; }

            public bool IsCompleted => Inner.IsCompleted;

            public int AwaitCount => Inner.AwaitCount;

            public void SetResult(int value) => Inner.SetResult();

            public void SetException(Exception exception) => Inner.SetException(exception);

            public void SetCanceled(CancellationToken token) => Inner.SetCanceled(token);
        }

        /// <summary>A synchronous callback that records its call, then returns or throws as the case says.</summary>
        private sealed class Callback
        {
            private readonly CallbackMode _mode;
            private readonly Exception _fault;
            private readonly OperationCanceledException _cancel;

            public Callback(CallbackMode mode, Exception fault, OperationCanceledException cancel)
            {
                _mode = mode;
                _fault = fault;
                _cancel = cancel;
            }

            public Trace Trace { get; } = new Trace();
#if NOPE_SYNC_FAST_PATH

            /// <summary>Whether a call ran inside the state machine of a private ...Core method or of a shared core (see <see cref="InCore"/>).</summary>
            public bool RanInCore { get; private set; }
#endif

            public T Call<T>(string name, object argument, T value)
            {
                Trace.Add(name, argument);
                Fail();
                return value;
            }

            public T Call<T>(string name, T value)
            {
                Trace.Add(name);
                Fail();
                return value;
            }

            public void Act(string name, object argument)
            {
                Trace.Add(name, argument);
                Fail();
            }

            public void Act(string name)
            {
                Trace.Add(name);
                Fail();
            }

            /// <summary>Every call ends here: notes where it ran, then returns or throws as the case says.</summary>
            private void Fail()
            {
#if NOPE_SYNC_FAST_PATH
                RanInCore |= InCore(true);
#endif
                if (_mode == CallbackMode.Throws) throw _fault;
                if (_mode == CallbackMode.Cancels) throw _cancel;
            }
        }

        /// <summary>
        /// An asynchronous callback in one of the states of <see cref="AsyncModes.ForAsyncCallbacks"/>: it records its call, then
        /// throws before it returns its task, or returns a task that is completed or pending with a value, a fault or a
        /// cancellation (an OperationCanceledException instance). It also serves as the handler of the Safe family, and
        /// records what the handler received.
        /// </summary>
        private sealed class AsyncCallback<TTask, T>
        {
            private readonly Func<IManualSource<T>> _newSource;
            private readonly Func<IManualSource<T>, TTask> _taskOf;
            private T _value;

            public AsyncCallback(AsyncMode mode, Exception fault, OperationCanceledException cancel, Func<IManualSource<T>> newSource, Func<IManualSource<T>, TTask> taskOf)
            {
                Mode = mode;
                Fault = fault;
                Cancel = cancel;
                _newSource = newSource;
                _taskOf = taskOf;
                Handler = e =>
                {
                    Received.Add(e);
                    return Handled(e);
                };
            }

            public AsyncMode Mode { get; }

            public Exception Fault { get; }

            public OperationCanceledException Cancel { get; }

            public Trace Trace { get; } = new Trace();
#if NOPE_SYNC_FAST_PATH

            /// <summary>Whether <see cref="Call"/> ran inside the state machine of a private ...Core method (see <see cref="InCore"/>).</summary>
            public bool RanInCore { get; private set; }
#endif

            public IManualSource<T> Source { get; private set; }

            public Func<Exception, string> Handler { get; }

            /// <summary>What the handler received, in order.</summary>
            public List<Exception> Received { get; } = new List<Exception>();

            /// <summary>The synchronous reference: the callback returns <paramref name="value"/> or throws what its task would fail with.</summary>
            public T CallSync(string name, object argument, T value)
            {
                Trace.Add(name, argument);
                if (Mode == AsyncMode.CompletedFault || Mode == AsyncMode.PendingFault || Mode == AsyncMode.SyncThrow) throw Fault;
                if (AsyncModes.IsCancel(Mode)) throw Cancel;
                return value;
            }

            public TTask Call(string name, object argument, T value)
            {
                Trace.Add(name, argument);
#if NOPE_SYNC_FAST_PATH
                RanInCore |= InCore(false);
#endif
                if (Mode == AsyncMode.SyncThrow) throw Fault;
                if (Mode == AsyncMode.SyncCancel) throw Cancel;
                Source = _newSource();
                _value = value;
                if (!AsyncModes.IsPending(Mode)) Complete();
                return _taskOf(Source);
            }

            public void Release() => Complete();

            private void Complete()
            {
                if (AsyncModes.IsValue(Mode)) Source.SetResult(_value);
                else if (AsyncModes.IsCancel(Mode)) Source.SetException(Cancel);
                else Source.SetException(Fault);
            }
        }

        private static class Matrix
        {
            public static void SyncCallback<TSrc, TOut>(
                Flavor flavor,
                string overload,
                TSrc[] receivers,
                Failures failures,
                Func<TSrc, Callback, TOut> sync,
                Func<IManualSource<TSrc>> newSource,
                Func<IManualSource<TSrc>, Callback, Probe<TOut>> invoke,
                Func<IManualSource<TSrc>, int> statusReads)
            {
                foreach (var receiver in receivers)
                {
                    foreach (var state in ReceiverStates)
                    {
                        foreach (var mode in CallbackModes)
                        {
                            failures.Case();
                            var name = overload + ", receiver " + Describe.Value(receiver) + " " + state + ", callback " + mode;
                            var fault = new InvalidOperationException("the callback's fault");
                            var cancel = new ThrownCancellation("canceled by the callback", CallbackToken);
                            var receiverFault = new InvalidOperationException("the receiver's fault");
                            var receiverCancel = new ThrownCancellation("the receiver was canceled", ReceiverToken);

                            // The reference: the synchronous operator. A receiver that is not a value is a synchronous throw.
                            var referenceCallback = new Callback(mode, fault, cancel);
                            Outcome<TOut> reference;
                            if (IsValue(state)) reference = Outcome<TOut>.Capture(() => sync(receiver, referenceCallback));
                            else if (IsFault(state)) reference = Outcome<TOut>.Threw(receiverFault);
                            else reference = Outcome<TOut>.Threw(receiverCancel);

                            var callback = new Callback(mode, fault, cancel);
                            var source = newSource();
                            var pending = IsPending(state);
                            if (!pending) Complete(source, state, receiver, receiverFault, receiverCancel);
                            var probe = invoke(source, callback);
                            if (pending)
                            {
                                if (probe.IsCompleted) failures.Add(name, "completed before its receiver: " + probe.Outcome);
                                if (callback.Trace.Count != 0) failures.Add(name, "called back before its receiver completed: " + callback.Trace);
                                Complete(source, state, receiver, receiverFault, receiverCancel);
                            }

                            CheckOutcome(flavor, name, probe, reference, pending, failures, IsCanceledByToken(state) ? null : reference.Exception as OperationCanceledException);
                            if (probe.IsCompleted && probe.CompletedSynchronously == pending)
                            {
                                failures.Add(name, pending ? "completed within the call, but its receiver was pending" : "still pending when the call returned, but its receiver was completed (A6)");
                            }

                            if (!callback.Trace.Equals(referenceCallback.Trace)) failures.Add(name, "callback trace " + callback.Trace + ", the synchronous operator gives " + referenceCallback.Trace);
                            AwaitedOnce(name, "its receiver", source.AwaitCount, failures);
                            if (statusReads != null && state == ReceiverState.CompletedValue && statusReads(source) != 1)
                            {
                                failures.Add(name, "read the status of its completed receiver " + statusReads(source) + " times; one await reads it once (#82)");
                            }
#if NOPE_SYNC_FAST_PATH

                            if (state == ReceiverState.CompletedValue && mode == CallbackMode.Returns && callback.RanInCore)
                            {
                                failures.Add(name, "ran its callback inside the async core, not in the fast path of its entry (#82)");
                            }
#endif
                        }
                    }
                }
            }

            public static void AsyncCallback<TTask, TCb, TOut>(
                Flavor flavor,
                string overload,
                bool safe,
                Result<int, string>[] receivers,
                Failures failures,
                Func<AsyncMode, Exception, OperationCanceledException, AsyncCallback<TTask, TCb>> newCallback,
                Func<Result<int, string>, AsyncCallback<TTask, TCb>, TOut> sync,
                Func<IManualSource<Result<int, string>>> newSource,
                Func<IManualSource<Result<int, string>>, AsyncCallback<TTask, TCb>, Probe<TOut>> invoke,
                Func<IManualSource<Result<int, string>>, int> statusReads)
            {
                foreach (var receiver in receivers)
                {
                    foreach (var state in ReceiverStates)
                    {
                        foreach (var mode in AsyncModes.ForAsyncCallbacks)
                        {
                            failures.Case();
                            var name = overload + ", receiver " + Describe.Value(receiver) + " " + state + ", callback " + mode;
                            var receiverFault = new InvalidOperationException("the receiver's fault");
                            var receiverCancel = new ThrownCancellation("the receiver was canceled", ReceiverToken);

                            var fault = new InvalidOperationException("the callback's fault");
                            var cancel = new ThrownCancellation("canceled by the callback", CallbackToken);
                            var referenceCallback = newCallback(mode, fault, cancel);
                            var callback = newCallback(mode, fault, cancel);
                            Outcome<TOut> reference;
                            if (IsValue(state)) reference = Outcome<TOut>.Capture(() => sync(receiver, referenceCallback));
                            else if (IsFault(state)) reference = Outcome<TOut>.Threw(receiverFault);
                            else reference = Outcome<TOut>.Threw(receiverCancel);

                            var source = newSource();
                            var receiverPending = IsPending(state);
                            if (!receiverPending) Complete(source, state, receiver, receiverFault, receiverCancel);
                            var probe = invoke(source, callback);
                            if (receiverPending)
                            {
                                if (probe.IsCompleted) failures.Add(name, "completed before its receiver: " + probe.Outcome);
                                if (callback.Trace.Count != 0) failures.Add(name, "called back before its receiver completed: " + callback.Trace);
                                Complete(source, state, receiver, receiverFault, receiverCancel);
                            }

                            var callbackPending = callback.Source != null && AsyncModes.IsPending(mode);
                            if (callbackPending)
                            {
                                if (probe.IsCompleted) failures.Add(name, "completed before the callback's task (not awaited): " + probe.Outcome);
                                callback.Release();
                            }

                            // The cancellation whose instance X7 is about: the callback's (seen by the caller, or by a Safe handler) or the receiver's.
                            OperationCanceledException thrown = null;
                            if (IsCancel(state) && !IsCanceledByToken(state)) thrown = receiverCancel;
                            else if (IsValue(state) && AsyncModes.IsCancel(mode) && callback.Trace.Count != 0) thrown = callback.Cancel;

                            if (safe && IsValue(state) && mode != AsyncMode.CompletedValue && mode != AsyncMode.PendingValue && callback.Trace.Count != 0)
                            {
                                // The Safe family: the callback's failure goes to the handler. X7: a new instance when the callback failed
                                // before its task was pending, for every receiver; the thrown instance after.
                                CheckOutcome(flavor, name, probe, reference, false, failures, null);
                                HandlerReceived(flavor, name, callback, thrown, AsyncModes.IsPending(mode), failures);
                            }
                            else
                            {
                                CheckOutcome(flavor, name, probe, reference, receiverPending || callbackPending, failures, thrown);
                                if (callback.Received.Count != 0) failures.Add(name, "the handler ran " + callback.Received.Count + " times, for a callback that did not fail");
                            }

                            if (probe.CompletedSynchronously == (receiverPending || callbackPending))
                            {
                                failures.Add(name, receiverPending || callbackPending ? "completed within the call, but an input was pending" : "still pending when the call returned, but no input was pending (A6)");
                            }

                            if (!callback.Trace.Equals(referenceCallback.Trace)) failures.Add(name, "callback trace " + callback.Trace + ", the synchronous operator gives " + referenceCallback.Trace);
                            AwaitedOnce(name, "its receiver", source.AwaitCount, failures);
                            if (callback.Source != null) AwaitedOnce(name, "the callback's task", callback.Source.AwaitCount, failures);
                            if (statusReads != null && state == ReceiverState.CompletedValue && statusReads(source) != 1)
                            {
                                failures.Add(name, "read the status of its completed receiver " + statusReads(source) + " times; one await reads it once (#82)");
                            }
#if NOPE_SYNC_FAST_PATH

                            if (state == ReceiverState.CompletedValue && mode == AsyncMode.CompletedValue && callback.RanInCore)
                            {
                                failures.Add(name, "ran its callback inside the async core, not in the fast path of its entry (#82)");
                            }
#endif
                        }
                    }
                }
            }

            /// <summary>
            /// The outcome: never a throw at the call; the synchronous operator's outcome read as a task's (A1), the fault by
            /// instance; for a cancellation with a known instance, X7: a new instance with the same token, the base type and the
            /// default message when nothing was pending before the throw (UniTask), the thrown instance otherwise.
            /// </summary>
            private static void CheckOutcome<TOut>(
                Flavor flavor, string name, Probe<TOut> probe, Outcome<TOut> reference, bool suspended, Failures failures, OperationCanceledException thrown)
            {
                if (probe.IsPending)
                {
                    failures.Add(name, "never completed");
                    return;
                }

                if (probe.CompletionCount != 1) failures.Add(name, "completed " + probe.CompletionCount + " times");
                if (probe.Outcome.Kind == OutcomeKind.Threw)
                {
                    failures.Add(name, "threw at the call, instead of failing the returned task (A1): " + probe.Outcome);
                    return;
                }

                var expected = reference.AsAsync();
                if (!probe.Outcome.Equals(expected)) failures.Add(name, "outcome " + probe.Outcome + ", the synchronous operator gives " + expected);
                if (thrown == null || probe.Outcome.Kind != OutcomeKind.Canceled) return;

                var seen = probe.Outcome.Exception;
                if (flavor.NewCancellationBeforeSuspension && !suspended) IsANewInstance(name, seen, thrown, failures);
                else if (!ReferenceEquals(seen, thrown)) failures.Add(name, "expected the thrown cancellation (X7, #78), got " + Describe.Exception(seen));
            }

            private static void HandlerReceived<TTask, TCb>(Flavor flavor, string name, AsyncCallback<TTask, TCb> callback, OperationCanceledException thrown, bool afterSuspension, Failures failures)
            {
                if (callback.Received.Count != 1)
                {
                    failures.Add(name, "the handler ran " + callback.Received.Count + " times");
                    return;
                }

                var seen = callback.Received[0];
                if (thrown == null)
                {
                    if (!ReferenceEquals(seen, callback.Fault)) failures.Add(name, "the handler received " + Describe.Exception(seen) + ", not the callback's fault");
                }
                else if (flavor.NewCancellationBeforeSuspension && !afterSuspension)
                {
                    IsANewInstance(name + ", what the handler received", seen, thrown, failures);
                }
                else if (!ReferenceEquals(seen, thrown))
                {
                    failures.Add(name, "the handler received " + Describe.Exception(seen) + ", not the thrown cancellation (X7, #78)");
                }
            }

            private static void IsANewInstance(string name, Exception seen, OperationCanceledException thrown, Failures failures)
            {
                var canceled = seen as OperationCanceledException;
                if (canceled == null)
                {
                    failures.Add(name, "expected a cancellation, got " + Describe.Exception(seen));
                    return;
                }

                if (ReferenceEquals(seen, thrown)) failures.Add(name, "expected a new instance (X7, #78), got the thrown one");
                if (seen.GetType() != typeof(OperationCanceledException)) failures.Add(name, "expected the base type (X7, #78), got " + seen.GetType().Name);
                if (!canceled.CancellationToken.Equals(thrown.CancellationToken)) failures.Add(name, "expected the token " + Describe.Token(thrown.CancellationToken));
                if (seen.Message != new OperationCanceledException(thrown.CancellationToken).Message) failures.Add(name, "expected the default message (X7, #78), got \"" + seen.Message + "\"");
            }

            private static void AwaitedOnce(string name, string what, int count, Failures failures)
            {
                // -1: the Awaitable kit does not count awaits; its double throws on a second one.
                if (count >= 0 && count != 1) failures.Add(name, "awaited " + what + " " + count + " times (A5)");
            }

            private static void Complete<TSrc>(IManualSource<TSrc> source, ReceiverState state, TSrc value, Exception fault, OperationCanceledException cancel)
            {
                if (IsValue(state)) source.SetResult(value);
                else if (IsFault(state)) source.SetException(fault);
                else if (IsCanceledByToken(state)) source.SetCanceled(cancel.CancellationToken);
                else source.SetException(cancel);
            }
        }

        private static bool IsPending(ReceiverState state) =>
            state == ReceiverState.PendingValue || state == ReceiverState.PendingFault || state == ReceiverState.PendingCancel || state == ReceiverState.PendingCanceledByToken;

        private static bool IsValue(ReceiverState state) => state == ReceiverState.CompletedValue || state == ReceiverState.PendingValue;

        private static bool IsFault(ReceiverState state) => state == ReceiverState.CompletedFault || state == ReceiverState.PendingFault;

        private static bool IsCancel(ReceiverState state) => !IsValue(state) && !IsFault(state);

        private static bool IsCanceledByToken(ReceiverState state) =>
            state == ReceiverState.CompletedCanceledByToken || state == ReceiverState.PendingCanceledByToken;
#if NOPE_SYNC_FAST_PATH

        /// <summary>
        /// Whether the caller runs inside the state machine of a private ...Core method ("&lt;MapCore&gt;d__12"). Where the
        /// fast path is compiled, an entry whose receiver has already succeeded calls the callback itself and falls back to
        /// its core only otherwise (#82). An entry that hands every receiver to its core reads the status once (in the
        /// core's await) and completes within the call, so the other checks cannot tell it from the fast path. The frame
        /// types are read one by one: StackTrace.ToString() prints an async frame under the method's own name. .NET only:
        /// IL2CPP does not keep these frames reliably, so the Unity runs do not compile this check.
        /// With <paramref name="orShared"/>, the state machine of a shared core of the UniTask flavor counts as well
        /// (#238: "&lt;Then&gt;d__3", nested in AsyncCoreUniTask). A synchronous callback asks for that: every UniTask
        /// overload that takes one has a fast path. An asynchronous callback does not: Map, Ensure, Tap and Match with a
        /// state run it in the shared core by design, and Bind's entry, which has a fast path, is covered by the reads of
        /// the status (one for a completed receiver, two for a pending one: SyncFastPath_UniTask_ExistsExactlyInTheBuildsThatSelectIt).
        /// </summary>
        private static bool InCore(bool orShared)
        {
            foreach (var frame in new System.Diagnostics.StackTrace(false).GetFrames())
            {
                var type = frame.GetMethod()?.DeclaringType;
                if (type == null || !type.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                if (type.Name.Contains("Core>")) return true;
                if (orShared && type.DeclaringType != null && type.DeclaringType.Name == "AsyncCoreUniTask") return true;
            }

            return false;
        }
#endif
    }
}
