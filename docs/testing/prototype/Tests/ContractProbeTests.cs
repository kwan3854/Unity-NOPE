using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.Contract
{
    /// <summary>
    /// Probes that pin the 1.4.1 behaviors the contract document calls out explicitly.
    /// Each assertion is a sentence of docs/testing/behavior-contract.md.
    /// </summary>
    public sealed class ContractProbeTests
    {
        private static readonly Func<Exception, string> TypeName = e => e.GetType().Name;

        // Typed delegates: a bare `x => throw ...` lambda is ambiguous between the synchronous and the
        // task-returning overloads of MapSafe / BindSafe / TapSafe / Result.Of (CS0121).
        private static Func<int, int> Throwing(Exception e) => x => throw e;
        private static Func<int> ThrowingFunc(Exception e) => () => throw e;
        private static Action<int> ThrowingAction(Exception e) => x => throw e;
        private static Func<int, Result<int, string>> ThrowingBinder(Exception e) => x => throw e;

        private static CancellationToken CanceledToken()
        {
            var source = new CancellationTokenSource();
            source.Cancel();
            return source.Token;
        }

        // ---- types -------------------------------------------------------------------------

        [Test]
        public void Default_Result_IsFailure_WithDefaultError()
        {
            Result<int, string> d = default;
            Assert.That(d.IsFailure, Is.True);
            Assert.That(d.Error, Is.Null);
            Assert.That(d == Result<int, string>.Failure(null), Is.True);
            Assert.That(d.GetHashCode(), Is.EqualTo(0));
        }

        [Test]
        public void Result_Accessors_Throw_WithTheseMessages()
        {
            var v = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Failure("e").Value; });
            var e = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Success(1).Error; });
            var m = Assert.Throws<InvalidOperationException>(() => { var _ = Maybe<int>.None.Value; });
            var g = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow());
            Assert.That(v.Message, Is.EqualTo("Attempted to access Value of a failed Result."));
            Assert.That(e.Message, Is.EqualTo("Attempted to access Error of a successful Result."));
            Assert.That(m.Message, Is.EqualTo("No value in Maybe."));
            Assert.That(g.Message, Is.EqualTo("No value present in Maybe."));
        }

        [Test]
        public void Result_NullPayloads_AreAllowed_AndHashToZero()
        {
            var s = Result<string, string>.Success(null);
            var f = Result<string, string>.Failure(null);
            Assert.That(s.IsSuccess, Is.True);
            Assert.That(s.Value, Is.Null);
            Assert.That(f.Error, Is.Null);
            Assert.That(s.GetHashCode(), Is.EqualTo(0));
            Assert.That(f.GetHashCode(), Is.EqualTo(0));
            Assert.That(s == f, Is.False, "same hash, not equal");
            Assert.That(Result<int, int>.Success(5).GetHashCode(), Is.EqualTo(5.GetHashCode()));
            Assert.That(Result<int, int>.Success(5) == Result<int, int>.Failure(5), Is.False);
        }

        [Test]
        public void Maybe_From_Null_IsNone_AndDefaultIsNone()
        {
            Assert.That(Maybe<string>.From(null).HasNoValue, Is.True);
            Assert.That(default(Maybe<int>).HasNoValue, Is.True);
            Assert.That(Maybe<int?>.From(null).HasNoValue, Is.True);
            Maybe<string> viaOperator = (string)null;
            Assert.That(viaOperator.HasNoValue, Is.True);
            Assert.That(Maybe<int>.None.GetHashCode(), Is.EqualTo(0));
            Assert.That(Maybe<int>.From(0) == Maybe<int>.None, Is.False);
            Assert.That(Maybe<int>.From(0).GetHashCode(), Is.EqualTo(0), "From(0) and None collide, but are not equal");
        }

        [Test]
        public void Unit_HasNoEqualityMembersOfItsOwn()
        {
            Assert.That(typeof(IEquatable<Unit>).IsAssignableFrom(typeof(Unit)), Is.False);
            Assert.That(default(Unit).Equals(Unit.Value), Is.True, "ValueType.Equals");
            Assert.That(Result<Unit, string>.Success(Unit.Value) == Result<Unit, string>.Success(default), Is.True);
        }

        // ---- null callbacks ----------------------------------------------------------------

        [Test]
        public void NullCallback_ThrowsNullReference_OnlyWhenItWouldBeInvoked()
        {
            Func<int, int> selector = null;
            Assert.Throws<NullReferenceException>(() => Result<int, string>.Success(1).Map(selector));
            Assert.DoesNotThrow(() => Result<int, string>.Failure("e").Map(selector));
            Func<int, Maybe<int>> binder = null;
            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(1).Bind(binder));
            Assert.DoesNotThrow(() => Maybe<int>.None.Bind(binder));
        }

        [Test]
        public void SafeFamily_NullCallback_BecomesAFailure_ThroughTheHandler()
        {
            Func<int, int> selector = null;
            Action<int> action = null;
            Func<int> func = null;
            Expect.Equal(Result<int, string>.Success(1).MapSafe(selector, TypeName), Result<int, string>.Failure("NullReferenceException"));
            Expect.Equal(Result<int, string>.Success(1).TapSafe(action, TypeName), Result<int, string>.Failure("NullReferenceException"));
            Expect.Equal(Result.Of(func, TypeName), Result<int, string>.Failure("NullReferenceException"));
        }

        [Test]
        public void SafeFamily_NullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Expect.Equal(Result<int, string>.Success(1).MapSafe(x => x + 1, handler), Result<int, string>.Success(2));
            Assert.Throws<NullReferenceException>(() => Result<int, string>.Success(1).MapSafe(Throwing(new InvalidOperationException()), handler));
        }

        [Test]
        public void SafeFamily_HandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("handler");
            var a = Assert.Throws<InvalidOperationException>(() =>
                Result<int, string>.Success(1).MapSafe(Throwing(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            var b = Assert.Throws<InvalidOperationException>(() =>
                Result<int, string>.Success(1).TapSafe(ThrowingAction(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            var c = Assert.Throws<InvalidOperationException>(() =>
                Result.Of(ThrowingFunc(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            Assert.That(a, Is.SameAs(boom));
            Assert.That(b, Is.SameAs(boom));
            Assert.That(c, Is.SameAs(boom));
        }

        [Test]
        public void SafeFamily_HandlerReceivesTheThrownInstance()
        {
            var boom = new InvalidOperationException("x");
            Exception seen = null;
            Result<int, string>.Success(1).MapSafe(Throwing(boom), e => { seen = e; return "h"; });
            Assert.That(seen, Is.SameAs(boom));
        }

        // ---- cancellation ------------------------------------------------------------------

        [Test]
        public void Sync_Cancellation_IsConvertedToAFailure_BySafeFamilyAndOf()
        {
            Expect.Equal(Result.Of(ThrowingFunc(new OperationCanceledException()), TypeName),
                Result<int, string>.Failure("OperationCanceledException"));
            Expect.Equal(Result<int, string>.Success(1).MapSafe(Throwing(new OperationCanceledException()), TypeName),
                Result<int, string>.Failure("OperationCanceledException"));
            Expect.Equal(Result<int, string>.Success(1).BindSafe(ThrowingBinder(new OperationCanceledException()), TypeName),
                Result<int, string>.Failure("OperationCanceledException"));
            Expect.Equal(Result<int, string>.Success(1).TapSafe(ThrowingAction(new OperationCanceledException()), TypeName),
                Result<int, string>.Failure("OperationCanceledException"));
        }

        // ---- Maybe null handling -----------------------------------------------------------

        [Test]
        public void Maybe_Map_Select_SelectMany_Or_TurnNullIntoNone()
        {
            Assert.That(Maybe<string>.From("a").Map(_ => (string)null).HasNoValue, Is.True);
            Assert.That(Maybe<string>.From("a").Select(_ => (string)null).HasNoValue, Is.True);
            Assert.That(Maybe<string>.From("a").SelectMany(_ => Maybe<string>.From("b"), (x, y) => (string)null).HasNoValue, Is.True);
            Assert.That(Maybe<string>.None.Or((string)null).HasNoValue, Is.True);
            Assert.That(Maybe<string>.None.GetValueOrDefault(), Is.Null);
            Assert.That(Maybe<int>.None.GetValueOrDefault(), Is.EqualTo(0));
        }

        [Test]
        public void Maybe_GetValueOrThrow_ThrowsTheGivenInstance()
        {
            var custom = new ArgumentException("mine");
            var thrown = Assert.Throws<ArgumentException>(() => Maybe<int>.None.GetValueOrThrow(custom));
            Assert.That(thrown, Is.SameAs(custom));
            Assert.That(Maybe<int>.From(3).GetValueOrThrow(custom), Is.EqualTo(3));
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        public void Maybe_From_DestroyedUnityObject_HasValue_TheGenericNullCheckIsAReferenceCheck()
        {
            var go = new UnityEngine.GameObject("nope-probe");
            UnityEngine.Object.DestroyImmediate(go);
            Assert.That(go == null, Is.True, "Unity's overloaded == reports the destroyed object as null");
            Assert.That(Maybe<UnityEngine.GameObject>.From(go).HasValue, Is.True);
        }
#endif

        // ---- collections -------------------------------------------------------------------

        [Test]
        public void Choose_Sync_IsLazy_ArgumentChecksRunOnEnumeration_AndTheSelectorRunsPerEnumeration()
        {
            IEnumerable<Maybe<int>> nullSource = null;
            IEnumerable<int> deferred = null;
            Assert.DoesNotThrow(() => deferred = nullSource.Choose());
            var ex = Assert.Throws<ArgumentNullException>(() => deferred.ToArray());
            Assert.That(ex.ParamName, Is.EqualTo("source"));

            Func<int, int> nullSelector = null;
            IEnumerable<int> deferred2 = null;
            Assert.DoesNotThrow(() => deferred2 = new Maybe<int>[] { 1 }.Choose(nullSelector));
            Assert.That(Assert.Throws<ArgumentNullException>(() => deferred2.ToArray()).ParamName, Is.EqualTo("selector"));

            var calls = 0;
            var lazy = new Maybe<int>[] { 1, Maybe<int>.None, 3 }.Choose(x => { calls++; return x * 10; });
            Assert.That(calls, Is.EqualTo(0));
            CollectionAssert.AreEqual(new[] { 10, 30 }, lazy.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 30 }, lazy.ToArray());
            Assert.That(calls, Is.EqualTo(4), "enumerated twice");
        }

        [Test]
        public void TryFirst_TryLast_TryFind_NullItems_BecomeNone()
        {
            Assert.That(new[] { null, "a" }.TryFirst().HasNoValue, Is.True, "first item is null");
            Assert.That(new[] { "a", null }.TryLast().HasNoValue, Is.True, "last item is null");
            Assert.That(new[] { null, "a" }.TryFirst(x => true).HasNoValue, Is.True, "the first match is null, the search stops there");
            Expect.Equal(new[] { "a", null }.TryLast(x => true), Maybe<string>.None);
            Expect.Equal(new[] { null, "a" }.TryLast(x => true), Maybe<string>.From("a"));
            IDictionary<string, string> dict = new Dictionary<string, string> { { "k", null } };
            Assert.That(dict.TryFind("k").HasNoValue, Is.True, "key present with a null value");
            Assert.That(dict.TryFind("missing").HasNoValue, Is.True);
            Assert.Throws<ArgumentNullException>(() => dict.TryFind(null), "Dictionary's own null-key check");
        }

        [Test]
        public void TryFirst_TryLast_EagerArgumentChecks()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullPredicate = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryFirst()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TryFirst(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryLast()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TryLast(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            IDictionary<int, int> nullDict = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullDict.TryFind(1)).ParamName, Is.EqualTo("dict"));
        }

        // ---- Combine -----------------------------------------------------------------------

        [Test]
        public void Combine_Sync_FirstFailureInArgumentOrder_EmptyIsSuccess_NullArrayThrows()
        {
            var ok = Result<int, string>.Success(1);
            var f1 = Result<int, string>.Failure("e1");
            var f2 = Result<string, string>.Failure("e2");
            Expect.Equal(Result.Combine(ok, f2), Result<Unit, string>.Failure("e2"));
            Expect.Equal(Result.Combine(f1, f2), Result<Unit, string>.Failure("e1"));
            Expect.Equal(Result.CombineValues(f1, f2), Result<(int, string), string>.Failure("e1"));
            Expect.Equal(Result.CombineValues(ok, Result<string, string>.Success("s")), Result<(int, string), string>.Success((1, "s")));

            Assert.That(Result.Combine(new Result<Unit, string>[0]).IsSuccess, Is.True);
            var empty = Result.CombineValues(new Result<int, string>[0]);
            Assert.That(empty.IsSuccess, Is.True);
            Assert.That(empty.Value, Is.Empty);
            // Two to five arguments of one type bind to the fixed-arity (tuple) overload, not to params.
            Expect.Equal(Result.CombineValues(ok, Result<int, string>.Success(2), Result<int, string>.Success(3)),
                Result<(int, int, int), string>.Success((1, 2, 3)));
            CollectionAssert.AreEqual(new[] { 1, 2 }, Result.CombineValues(new[] { ok, Result<int, string>.Success(2) }).Value);
            Expect.Equal(Result.CombineValues(new[] { ok, Result<int, string>.Failure("x"), Result<int, string>.Failure("y") }).Error, "x");

            Result<int, string>[] nullArray = null;
            Assert.Throws<NullReferenceException>(() => Result.CombineValues(nullArray));
            Result<Unit, string>[] nullUnits = null;
            Assert.Throws<NullReferenceException>(() => Result.Combine(nullUnits));
        }

#if NOPE_UNITASK
        // ---- UniTask: cancellation ---------------------------------------------------------

        [Test]
        public void UniTask_Cancellation_OfTheCallback_IsConvertedToAFailure_BySafeFamilyAndOf()
        {
            var of = UniTaskProbe.Observe(() => Result.Of(() => UniTask.FromCanceled<int>(), TypeName));
            Expect.Equal(of.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));

            var mapSafe = UniTaskProbe.Observe(() => Result<int, string>.Success(1).MapSafe(x => UniTask.FromCanceled<int>(), TypeName));
            Expect.Equal(mapSafe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));

            var bindSafe = UniTaskProbe.Observe(() => Result<int, string>.Success(1).BindSafe(x => UniTask.FromCanceled<Result<int, string>>(), TypeName));
            Expect.Equal(bindSafe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));

            var tapSafe = UniTaskProbe.Observe(() => Result<int, string>.Success(1).TapSafe(x => UniTask.FromCanceled(), TypeName));
            Expect.Equal(tapSafe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));
        }

        [Test]
        public void UniTask_Cancellation_OfTheSource_Propagates_EvenThroughTheSafeFamily()
        {
            var handled = 0;
            var mapSafe = UniTaskProbe.Observe(() => UniTask.FromCanceled<Result<int, string>>().MapSafe(x => x + 1, e => { handled++; return "h"; }));
            Assert.That(mapSafe.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            var tapSafe = UniTaskProbe.Observe(() => UniTask.FromCanceled<Result<int, string>>().TapSafe(x => { }, e => { handled++; return "h"; }));
            Assert.That(tapSafe.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            var boom = new InvalidOperationException("source");
            var faulted = UniTaskProbe.Observe(() => UniTask.FromException<Result<int, string>>(boom).BindSafe(x => Result<int, string>.Success(x), e => { handled++; return "h"; }));
            Expect.Equal(faulted.Outcome, Outcome<Result<int, string>>.Faulted(boom));
            Assert.That(handled, Is.EqualTo(0), "the handler only sees exceptions of the callback");
        }

        // ---- UniTask: completion shape -----------------------------------------------------

        [Test]
        public void UniTask_SyncThrowOfACallback_BecomesAFaultedTask_NotASynchronousThrow()
        {
            var boom = new InvalidOperationException("boom");
            Func<int, UniTask<int>> throwing = x => throw boom;
            Func<int, UniTask<int>> nullSelector = null;

            Expect.Equal(UniTaskProbe.Observe(() => Result<int, string>.Success(1).Map(throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom));
            Assert.That(UniTaskProbe.Observe(() => Result<int, string>.Success(1).Map(nullSelector)).Outcome.Kind,
                Is.EqualTo(OutcomeKind.Faulted), "null callback: NullReferenceException through the task");
            Assert.That(UniTaskProbe.Observe(() => Result.SuccessIf((Func<UniTask<bool>>)null, 1, "e")).Outcome.Kind,
                Is.EqualTo(OutcomeKind.Faulted));
        }

        [Test]
        public void UniTask_OrElse_SyncSource_IsNotAnAsyncMethod_TheFallbackThrowsSynchronously()
        {
            var boom = new InvalidOperationException("boom");

            // Result.OrElse(Result, Func<UniTask<Result>>)
            var r = UniTaskProbe.Observe(() => Result<int, string>.Failure("e").OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(r.Outcome, Outcome<Result<int, string>>.Threw(boom));
            // Maybe.OrElse(Maybe, Func<UniTask<Maybe>>)
            var m = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UniTask<Maybe<int>>>(() => throw boom)));
            Expect.Equal(m.Outcome, Outcome<Maybe<int>>.Threw(boom));
            // Maybe.OrElse(Maybe, Func<UniTask<Result>>)
            var mr = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(mr.Outcome, Outcome<Result<int, string>>.Threw(boom));

            // The same call with an asynchronous source is an async method: faulted task.
            var asyncSource = UniTaskProbe.Observe(() => UniTask.FromResult(Result<int, string>.Failure("e")).OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(asyncSource.Outcome, Outcome<Result<int, string>>.Faulted(boom));

            // Success: the fallback is not invoked, the task is already completed.
            var calls = 0;
            var ok = UniTaskProbe.Observe(() => Result<int, string>.Success(1).OrElse(() => { calls++; return UniTask.FromResult(Result<int, string>.Success(2)); }));
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void UniTask_CompletedInputs_CompleteSynchronously()
        {
            var a = UniTaskProbe.Observe(() => UniTask.FromResult(Result<int, string>.Success(1)).Bind(x => UniTask.FromResult(Result<int, string>.Success(x + 1))));
            Assert.That(a.CompletedSynchronously, Is.True);
            Expect.Equal(a.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(2)));
        }

        // ---- UniTask: Or / Combine leave tasks un-awaited ----------------------------------

        [Test]
        public void UniTask_Or_DoesNotAwaitTheFallbackTask_WhenTheResultIsASuccess()
        {
            var fallback = new ManualUniTask<Result<int, string>>();
            var probe = UniTaskProbe.Observe(() => Result<int, string>.Success(1).Or(fallback.Task));
            Assert.That(probe.CompletedSynchronously, Is.True, "completed while the fallback task is still pending");
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            fallback.SetException(new InvalidOperationException("nobody observes this"));
            fallback.MarkObserved();
        }

        [Test]
        public void UniTask_Or_AwaitsTheFallbackTask_WhenTheResultIsAFailure()
        {
            var fallback = new ManualUniTask<Result<int, string>>();
            var probe = UniTaskProbe.Observe(() => Result<int, string>.Failure("e").Or(fallback.Task));
            Assert.That(probe.IsPending, Is.True);
            fallback.SetResult(Result<int, string>.Failure("e2"));
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("e2")));
        }

        [Test]
        public void UniTask_Combine_AwaitsInArgumentOrder_AndStopsAtTheFirstFailure()
        {
            var first = new ManualUniTask<Result<int, string>>();
            var second = new ManualUniTask<Result<int, string>>();
            var probe = UniTaskProbe.Observe(() => Result.Combine(first.Task, second.Task));

            // The second task fails first in time; Combine is still waiting for the first.
            second.SetResult(Result<int, string>.Failure("second"));
            Assert.That(probe.IsPending, Is.True, "Combine awaits in argument order, not completion order");
            first.SetResult(Result<int, string>.Failure("first"));
            Expect.Equal(probe.Outcome, Outcome<Result<Unit, string>>.OfValue(Result<Unit, string>.Failure("first")));

            // Short-circuit: after a failure the remaining tasks are never awaited.
            var a = new ManualUniTask<Result<int, string>>();
            var b = new ManualUniTask<Result<int, string>>();
            var shortCircuit = UniTaskProbe.Observe(() => Result.CombineValues(a.Task, b.Task));
            a.SetResult(Result<int, string>.Failure("a"));
            Assert.That(shortCircuit.IsCompleted, Is.True, "completed while the second task is still pending");
            Expect.Equal(shortCircuit.Outcome, Outcome<Result<(int, int), string>>.OfValue(Result<(int, int), string>.Failure("a")));
            b.SetException(new InvalidOperationException("nobody observes this"));
            b.MarkObserved();
        }

        [Test]
        public void UniTask_Combine_Params_Empty_NullArray()
        {
            var empty = UniTaskProbe.Observe(() => Result.CombineValues(new UniTask<Result<int, string>>[0]));
            Assert.That(empty.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(empty.Outcome.Value.Value, Is.Empty);
            UniTask<Result<int, string>>[] nullArray = null;
            var nul = UniTaskProbe.Observe(() => Result.CombineValues(nullArray));
            Assert.That(nul.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(nul.Outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        // ---- UniTask: collections ----------------------------------------------------------

        [Test]
        public void UniTask_Choose_IsEager_AndArgumentErrorsComeThroughTheTask()
        {
            var calls = 0;
            var probe = UniTaskProbe.Observe(() => new Maybe<int>[] { 1, Maybe<int>.None, 3 }.Choose(x => { calls++; return UniTask.FromResult(x * 10); }));
            Assert.That(calls, Is.EqualTo(2), "the selector already ran for every value");
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            Assert.That(calls, Is.EqualTo(2), "materialized: re-enumeration does not re-run the selector");
            Assert.That(probe.Outcome.Value, Is.InstanceOf<List<int>>());

            IEnumerable<Maybe<int>> nullSource = null;
            var nul = UniTaskProbe.Observe(() => nullSource.Choose(x => UniTask.FromResult(x)));
            Assert.That(nul.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "not a synchronous throw");
            Assert.That(((ArgumentNullException)nul.Outcome.Exception).ParamName, Is.EqualTo("source"));

            var asyncNull = UniTaskProbe.Observe(() => UniTask.FromResult<IEnumerable<Maybe<int>>>(null).Choose());
            Assert.That(((ArgumentNullException)asyncNull.Outcome.Exception).ParamName, Is.EqualTo("source"),
                "the parameter is named asyncSource (issue #51)");
        }

        [Test]
        public void UniTask_TryFirst_AsyncPredicate_StopsAtTheFirstMatch_AwaitsSequentially()
        {
            var trace = new Trace();
            var gates = new List<ManualUniTask<bool>>();
            var probe = UniTaskProbe.Observe(() => new[] { 1, 2, 3 }.TryFirst(x =>
            {
                trace.Add("predicate", x);
                var gate = new ManualUniTask<bool>();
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

        // ---- UniTask: identity of an OperationCanceledException (X7) -----------------------

        [Test]
        public void UniTask_Cancellation_TheInstanceIsReplaced_UnlessTheMethodHasSuspended()
        {
            var token = CanceledToken();
            var thrown = new OperationCanceledException("custom", token);
            Func<int, UniTask<int>> throwing = x => throw thrown;

            // Nothing was pending: the async method ends before its first suspension, and UniTask turns
            // the exception into a canceled task that only keeps the token.
            var notSuspended = UniTaskProbe.Observe(() => Result<int, string>.Success(1).Map(throwing));
            Assert.That(notSuspended.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            Assert.That(notSuspended.Outcome.Exception, Is.Not.SameAs(thrown));
            Assert.That(notSuspended.Outcome.Exception.Message, Is.Not.EqualTo("custom"));
            Assert.That(((OperationCanceledException)notSuspended.Outcome.Exception).CancellationToken, Is.EqualTo(token));

            // The receiver was pending: the method had suspended, and the instance is rethrown.
            var source = new ManualUniTask<Result<int, string>>();
            var suspended = UniTaskProbe.Observe(() => source.Task.Map(throwing));
            source.SetResult(Result<int, string>.Success(1));
            Assert.That(suspended.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            Assert.That(suspended.Outcome.Exception, Is.SameAs(thrown));
        }

        [Test]
        public void UniTask_SafeFamily_Cancellation_MapSafeAndBindSafeHandACopyToTheHandler_TapSafeAndOfTheInstance()
        {
            var token = CanceledToken();
            var thrown = new OperationCanceledException("custom", token);
            Exception seen = null;
            Func<Exception, string> handler = e => { seen = e; return "h"; };
            var ok = Result<int, string>.Success(1);

            // MapSafe and BindSafe wrap the callback in an async lambda. The lambda ends before it
            // suspends, so the handler receives a new exception with the same token, whatever the
            // state of the receiver.
            UniTaskProbe.Observe(() => ok.MapSafe(new Func<int, UniTask<int>>(x => throw thrown), handler));
            Assert.That(seen, Is.Not.SameAs(thrown), "MapSafe, receiver");
            Assert.That(((OperationCanceledException)seen).CancellationToken, Is.EqualTo(token));
            Assert.That(seen.Message, Is.Not.EqualTo("custom"));

            var pending = new ManualUniTask<Result<int, string>>();
            UniTaskProbe.Observe(() => pending.Task.MapSafe(new Func<int, UniTask<int>>(x => throw thrown), handler));
            pending.SetResult(ok);
            Assert.That(seen, Is.Not.SameAs(thrown), "MapSafe, pending task receiver");

            UniTaskProbe.Observe(() => ok.BindSafe(new Func<int, UniTask<Result<int, string>>>(x => throw thrown), handler));
            Assert.That(seen, Is.Not.SameAs(thrown), "BindSafe, receiver");
            Assert.That(((OperationCanceledException)seen).CancellationToken, Is.EqualTo(token));

            // TapSafe and Result.Of call the callback inside their own try block: the thrown instance.
            UniTaskProbe.Observe(() => ok.TapSafe(new Func<int, UniTask>(x => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "TapSafe");
            seen = null;
            UniTaskProbe.Observe(() => Result.Of(new Func<UniTask<int>>(() => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "Result.Of");

            // A synchronous callback on a task receiver goes through the synchronous overload: the instance.
            seen = null;
            UniTaskProbe.Observe(() => UniTask.FromResult(ok).MapSafe(Throwing(thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "MapSafe, task receiver, synchronous selector");
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void Awaitable_OrElse_SyncSource_IsAnAsyncMethod_TheFallbackThrowBecomesAFaultedTask()
        {
            var boom = new InvalidOperationException("boom");
            var r = AwaitableProbe.Observe(() => Result<int, string>.Failure("e").OrElse(new Func<UnityEngine.Awaitable<Result<int, string>>>(() => throw boom)));
            Expect.Equal(r.Outcome, Outcome<Result<int, string>>.Faulted(boom));
            var m = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UnityEngine.Awaitable<Maybe<int>>>(() => throw boom)));
            Expect.Equal(m.Outcome, Outcome<Maybe<int>>.Faulted(boom));
            var mr = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UnityEngine.Awaitable<Result<int, string>>>(() => throw boom)));
            Expect.Equal(mr.Outcome, Outcome<Result<int, string>>.Faulted(boom));
        }

        [Test]
        public void Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var a = AwaitableProbe.Observe(() => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(1))
                .Bind(x => ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(x + 1))));
            Assert.That(a.CompletedSynchronously, Is.True);
            Expect.Equal(a.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(2)));

            var failure = AwaitableProbe.Observe(() => Result<int, string>.Failure("e").Map(x => ManualAwaitable<int>.Completed(x)));
            Assert.That(failure.CompletedSynchronously, Is.True);
        }

        [Test]
        public void Awaitable_SyncThrowOfACallback_BecomesAFaultedTask_NotASynchronousThrow()
        {
            var boom = new InvalidOperationException("boom");
            Func<int, UnityEngine.Awaitable<int>> throwing = x => throw boom;
            Func<int, UnityEngine.Awaitable<int>> nullSelector = null;
            Expect.Equal(AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(throwing)).Outcome,
                Outcome<Result<int, string>>.Faulted(boom));
            Assert.That(AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(nullSelector)).Outcome.Kind,
                Is.EqualTo(OutcomeKind.Faulted));
        }

        [Test]
        public void Awaitable_Or_DoesNotAwaitTheFallbackTask_WhenTheResultIsASuccess()
        {
            var fallback = new ManualAwaitable<Result<int, string>>();
            var probe = AwaitableProbe.Observe(() => Result<int, string>.Success(1).Or(fallback.Task));
            Assert.That(probe.CompletedSynchronously, Is.True, "completed while the fallback task is still pending");
            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            fallback.SetResult(Result<int, string>.Success(2));
        }

        [Test]
        public void Awaitable_Cancellation_OfTheCallback_IsConvertedToAFailure_BySafeFamilyAndOf()
        {
            var of = AwaitableProbe.Observe(() => Result.Of(() => ManualAwaitable<int>.Canceled(), TypeName));
            Expect.Equal(of.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));
            var mapSafe = AwaitableProbe.Observe(() => Result<int, string>.Success(1).MapSafe(x => ManualAwaitable<int>.Canceled(), TypeName));
            Expect.Equal(mapSafe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException")));
        }

        // ---- Awaitable: identity of an OperationCanceledException (no X7 in this flavor) ----

        [Test]
        public void Awaitable_Cancellation_TheThrownInstanceIsKept_WhetherOrNotTheMethodHasSuspended()
        {
            var token = CanceledToken();
            var thrown = new OperationCanceledException("custom", token);
            Func<int, UnityEngine.Awaitable<int>> throwing = x => throw thrown;

            var notSuspended = AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(throwing));
            Assert.That(notSuspended.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            Assert.That(notSuspended.Outcome.Exception, Is.SameAs(thrown));

            var source = new ManualAwaitable<Result<int, string>>();
            var suspended = AwaitableProbe.Observe(() => source.Task.Map(throwing));
            source.SetResult(Result<int, string>.Success(1));
            Assert.That(suspended.Outcome.Kind, Is.EqualTo(OutcomeKind.Canceled));
            Assert.That(suspended.Outcome.Exception, Is.SameAs(thrown));
        }

        [Test]
        public void Awaitable_SafeFamily_Cancellation_EveryHandlerReceivesTheThrownInstance()
        {
            var thrown = new OperationCanceledException("custom", CanceledToken());
            Exception seen = null;
            Func<Exception, string> handler = e => { seen = e; return "h"; };
            var ok = Result<int, string>.Success(1);

            AwaitableProbe.Observe(() => ok.MapSafe(new Func<int, UnityEngine.Awaitable<int>>(x => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "MapSafe, receiver");
            seen = null;
            var pending = new ManualAwaitable<Result<int, string>>();
            AwaitableProbe.Observe(() => pending.Task.MapSafe(new Func<int, UnityEngine.Awaitable<int>>(x => throw thrown), handler));
            pending.SetResult(ok);
            Assert.That(seen, Is.SameAs(thrown), "MapSafe, pending task receiver");
            seen = null;
            AwaitableProbe.Observe(() => ok.BindSafe(new Func<int, UnityEngine.Awaitable<Result<int, string>>>(x => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "BindSafe, receiver");
            seen = null;
            AwaitableProbe.Observe(() => ok.TapSafe(new Func<int, UnityEngine.Awaitable>(x => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "TapSafe");
            seen = null;
            AwaitableProbe.Observe(() => Result.Of(new Func<UnityEngine.Awaitable<int>>(() => throw thrown), handler));
            Assert.That(seen, Is.SameAs(thrown), "Result.Of");
        }
#endif
    }
}
