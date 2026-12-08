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
#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Contract
{
    /// <summary>
    /// The explicit exceptions X1 to X7 of docs/testing/behavior-contract.md, section 8: one test per
    /// exception and flavor, named after the exception and its issue. When an issue changes the
    /// behavior, its test changes in the same pull request; X5 and X6 already pin the behavior of 1.4.2.
    /// </summary>
    public sealed class ExplicitExceptionTests
    {
        private static readonly Func<Exception, string> TypeName = e => e.GetType().Name;

        private static CancellationToken CanceledToken(string name) => CancelTokens.Create(name);

        // ---- X2 (#59), X4 (#62), X5 (#61): synchronous --------------------------------------------

        [Test]
        public void X2_SafeFamilyAndOf_ConvertACancellationIntoAFailure_Issue59()
        {
            Func<int> ofThrows = () => throw new OperationCanceledException();
            Func<int, int> selectorThrows = x => throw new OperationCanceledException();
            Func<int, Result<int, string>> binderThrows = x => throw new OperationCanceledException();
            Action<int> actionThrows = x => throw new OperationCanceledException();

            var canceled = Result<int, string>.Failure("OperationCanceledException");
            Expect.Equal(Result.Of(ofThrows, TypeName), canceled, "Result.Of");
            Expect.Equal(Result<int, string>.Success(1).MapSafe(selectorThrows, TypeName), canceled, "MapSafe");
            Expect.Equal(Result<int, string>.Success(1).BindSafe(binderThrows, TypeName), canceled, "BindSafe");
            Expect.Equal(Result<int, string>.Success(1).TapSafe(actionThrows, TypeName), canceled, "TapSafe");
        }

        [Test]
        public void X4_Maybe_NullBecomesNone_Issue62()
        {
            Assert.That(Maybe<string>.From("a").Map(_ => (string)null).HasNoValue, Is.True, "Map");
            Assert.That(Maybe<string>.From("a").Select(_ => (string)null).HasNoValue, Is.True, "Select");
            Assert.That(Maybe<string>.From("a").SelectMany(_ => Maybe<string>.From("b"), (x, y) => (string)null).HasNoValue, Is.True, "SelectMany");
            Assert.That(Maybe<string>.None.Or((string)null).HasNoValue, Is.True, "Or(T)");
            Assert.That(new[] { null, "a" }.TryFirst().HasNoValue, Is.True, "TryFirst: the first item is null");
            Assert.That(new[] { "a", null }.TryLast().HasNoValue, Is.True, "TryLast: the last item is null");
            Assert.That(new[] { null, "a" }.TryFirst(x => true).HasNoValue, Is.True, "TryFirst(predicate): the first match is null, the search stops there");
            Expect.Equal(new[] { null, "a" }.TryLast(x => true), Maybe<string>.From("a"));
            IDictionary<string, string> dict = new Dictionary<string, string> { { "k", null } };
            Assert.That(dict.TryFind("k").HasNoValue, Is.True, "TryFind: the key maps to null");
            Assert.That(dict.TryFind("missing").HasNoValue, Is.True);
            Assert.Throws<ArgumentNullException>(() => dict.TryFind(null), "the dictionary's own null-key check");
        }

        [Test]
        public void X5_Choose_Sync_ChecksItsArgumentsAtTheCall_ButEnumeratesLazily_Issue61()
        {
            // Changed in 1.4.2 by #61: the checks run at the call (before: at the first MoveNext).
            IEnumerable<Maybe<int>> nullSource = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.Choose()).ParamName, Is.EqualTo("source"));
            Func<int, int> nullSelector = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => new Maybe<int>[] { 1 }.Choose(nullSelector)).ParamName, Is.EqualTo("selector"));

            // Unchanged: nothing runs before enumeration, and the selector runs again on every enumeration.
            var calls = 0;
            var lazy = new Maybe<int>[] { 1, Maybe<int>.None, 3 }.Choose(x =>
            {
                calls++;
                return x * 10;
            });
            Assert.That(calls, Is.EqualTo(0));
            CollectionAssert.AreEqual(new[] { 10, 30 }, lazy.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 30 }, lazy.ToArray());
            Assert.That(calls, Is.EqualTo(4), "enumerated twice");
        }

#if NOPE_UNITASK
        // ---- UniTask ------------------------------------------------------------------------------

        [Test]
        public void X1_OrElse_UniTask_SyncReceiver_ThrowingFallback_Issue58()
        {
            // Not async methods in this flavor: the fallback's throw comes out of the call itself.
            var boom = new InvalidOperationException("boom");
            var r = UniTaskProbe.Observe(() => Result<int, string>.Failure("e").OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(r.Outcome, Outcome<Result<int, string>>.Threw(boom), "Result.OrElse(Result, Func<UniTask<Result>>)");
            var m = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UniTask<Maybe<int>>>(() => throw boom)));
            Expect.Equal(m.Outcome, Outcome<Maybe<int>>.Threw(boom), "Maybe.OrElse(Maybe, Func<UniTask<Maybe>>)");
            var mr = UniTaskProbe.Observe(() => Maybe<int>.None.OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(mr.Outcome, Outcome<Result<int, string>>.Threw(boom), "Maybe.OrElse(Maybe, Func<UniTask<Result>>)");

            // With a task receiver the method is async: a faulted task.
            var taskReceiver = UniTaskProbe.Observe(() => ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Failure("e"))
                .OrElse(new Func<UniTask<Result<int, string>>>(() => throw boom)));
            Expect.Equal(taskReceiver.Outcome, Outcome<Result<int, string>>.Faulted(boom));

            // A success does not invoke the fallback, and the task is already completed.
            var calls = 0;
            var ok = UniTaskProbe.Observe(() => Result<int, string>.Success(1).OrElse(() =>
            {
                calls++;
                return ManualUniTask<Result<int, string>>.Completed(Result<int, string>.Success(2));
            }));
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void X2_SafeFamilyAndOf_UniTask_ConvertACanceledCallbackTaskIntoAFailure_Issue59()
        {
            var token = CanceledToken("X2 callback token");
            var canceled = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException"));
            Expect.Equal(UniTaskProbe.Observe(() => Result.Of(() => ManualUniTask<int>.Canceled(token), TypeName)).Outcome, canceled, "Result.Of");
            Expect.Equal(UniTaskProbe.Observe(() => Result<int, string>.Success(1).MapSafe(x => ManualUniTask<int>.Canceled(token), TypeName)).Outcome, canceled, "MapSafe");
            Expect.Equal(UniTaskProbe.Observe(() => Result<int, string>.Success(1).BindSafe(x => ManualUniTask<Result<int, string>>.Canceled(token), TypeName)).Outcome, canceled, "BindSafe");
            Expect.Equal(UniTaskProbe.Observe(() => Result<int, string>.Success(1).TapSafe(x => UniTask.FromCanceled(token), TypeName)).Outcome, canceled, "TapSafe");
        }

        [Test]
        public void X3_OrAndCombine_UniTask_NeverAwaitTheInputsTheyDoNotNeed_Issue60()
        {
            var fallback = new ManualUniTask<Result<int, string>>();
            var or = UniTaskProbe.Observe(() => Result<int, string>.Success(1).Or(fallback.Task));
            Assert.That(or.CompletedSynchronously, Is.True, "Or completed while the fallback task is still pending");
            Expect.Equal(or.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            fallback.SetException(new InvalidOperationException("nobody observes this"));
            Assert.That(fallback.AwaitCount, Is.EqualTo(0), "Or never awaits the fallback task");

            var a = new ManualUniTask<Result<int, string>>();
            var b = new ManualUniTask<Result<int, string>>();
            var combine = UniTaskProbe.Observe(() => Result.CombineValues(a.Task, b.Task));
            a.SetResult(Result<int, string>.Failure("a"));
            Assert.That(combine.IsPending, Is.False, "CombineValues completed while the second task is still pending");
            Expect.Equal(combine.Outcome, Outcome<Result<(int, int), string>>.OfValue(Result<(int, int), string>.Failure("a")));
            b.SetException(new InvalidOperationException("nobody observes this"));
            Assert.That(b.AwaitCount, Is.EqualTo(0), "CombineValues never awaits the tasks after the first failure");

            var c = new ManualUniTask<Result<int, string>>();
            var d = new ManualUniTask<Result<int, string>>();
            var combineUnit = UniTaskProbe.Observe(() => Result.Combine(c.Task, d.Task));
            c.SetResult(Result<int, string>.Failure("c"));
            Assert.That(combineUnit.IsPending, Is.False, "Combine completed while the second task is still pending");
            Expect.Equal(combineUnit.Outcome, Outcome<Result<Unit, string>>.OfValue(Result<Unit, string>.Failure("c")));
            d.SetException(new InvalidOperationException("nobody observes this"));
            Assert.That(d.AwaitCount, Is.EqualTo(0), "Combine never awaits the tasks after the first failure");
        }

        [Test]
        public void X5_Choose_UniTask_IsEager_AndMaterializesAList_Issue61()
        {
            var calls = 0;
            var probe = UniTaskProbe.Observe(() => new Maybe<int>[] { 1, Maybe<int>.None, 3 }.Choose(x =>
            {
                calls++;
                return ManualUniTask<int>.Completed(x * 10);
            }));
            Assert.That(calls, Is.EqualTo(2), "the selector already ran for every value");
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            Assert.That(calls, Is.EqualTo(2), "materialized: enumerating again does not run the selector again");
            Assert.That(probe.Outcome.Value, Is.InstanceOf<List<int>>());

            IEnumerable<Maybe<int>> nullSource = null;
            var nul = UniTaskProbe.Observe(() => nullSource.Choose(x => ManualUniTask<int>.Completed(x)));
            Assert.That(nul.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "an argument error comes through the task, not as a throw");
            Assert.That(((ArgumentNullException)nul.Outcome.Exception).ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void X6_AsyncCollections_UniTask_NullAwaitedSource_ParamNameIsTheParameter_Issue51()
        {
            // Resolved in 1.4.2 by #51 (before: "source" / "dict", the name of a local variable).
            // A1: the error faults the task; it is not thrown to the caller.
            var choose = UniTaskProbe.Observe(() => ManualUniTask<IEnumerable<Maybe<int>>>.Completed(null).Choose()).Outcome;
            Assert.That(choose.Kind, Is.EqualTo(OutcomeKind.Faulted), "Choose");
            Assert.That(((ArgumentNullException)choose.Exception).ParamName, Is.EqualTo("asyncSource"));
            Assert.That(choose.Exception.Message, Does.StartWith("The awaited sequence was null."));
            var tryFind = UniTaskProbe.Observe(() => ManualUniTask<IDictionary<int, int>>.Completed(null).TryFind(1)).Outcome;
            Assert.That(tryFind.Kind, Is.EqualTo(OutcomeKind.Faulted), "TryFind");
            Assert.That(((ArgumentNullException)tryFind.Exception).ParamName, Is.EqualTo("asyncDict"));
            Assert.That(tryFind.Exception.Message, Does.StartWith("The awaited dictionary was null."));
        }

        [Test]
        public void X7_Cancellation_UniTask_TheInstanceIsReplaced_UnlessTheMethodHasSuspended_Issue78()
        {
            var token = CanceledToken("X7 token");
            var thrown = new OperationCanceledException("custom", token);
            Func<int, UniTask<int>> throwing = x => throw thrown;

            // Nothing was pending: the async method ends before its first suspension, and UniTask turns
            // the exception into a canceled task that only keeps the token.
            var notSuspended = UniTaskProbe.Observe(() => Result<int, string>.Success(1).Map(throwing));
            Expect.Equal(notSuspended.Outcome, Outcome<Result<int, string>>.Canceled(token));
            Assert.That(notSuspended.Outcome.Exception, Is.Not.SameAs(thrown));
            Assert.That(notSuspended.Outcome.Exception.Message, Is.Not.EqualTo("custom"));

            // The receiver was pending: the method had suspended, and the instance is rethrown.
            var source = new ManualUniTask<Result<int, string>>();
            var suspended = UniTaskProbe.Observe(() => source.Task.Map(throwing));
            source.SetResult(Result<int, string>.Success(1));
            Expect.Equal(suspended.Outcome, Outcome<Result<int, string>>.Canceled(token));
            Assert.That(suspended.Outcome.Exception, Is.SameAs(thrown));

            // MapSafe and BindSafe wrap the callback in an async lambda that ends before it suspends: the
            // handler receives a copy with the same token. TapSafe and Result.Of: the thrown instance.
            // Every call returns the handler's error.
            Exception seen = null;
            Func<Exception, string> handler = e =>
            {
                seen = e;
                return "h";
            };
            var ok = Result<int, string>.Success(1);
            var handled = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("h"));

            void ACopyWithTheToken(string member)
            {
                Assert.That(seen, Is.InstanceOf<OperationCanceledException>(), member + ": the handler was called");
                Assert.That(seen, Is.Not.SameAs(thrown), member);
                Assert.That(((OperationCanceledException)seen).CancellationToken, Is.EqualTo(token), member);
            }

            var mapSafe = UniTaskProbe.Observe(() => ok.MapSafe(new Func<int, UniTask<int>>(x => throw thrown), handler));
            Expect.Equal(mapSafe.Outcome, handled, "MapSafe");
            ACopyWithTheToken("MapSafe");

            seen = null;
            var bindSafe = UniTaskProbe.Observe(() => ok.BindSafe(new Func<int, UniTask<Result<int, string>>>(x => throw thrown), handler));
            Expect.Equal(bindSafe.Outcome, handled, "BindSafe");
            ACopyWithTheToken("BindSafe");

            seen = null;
            var tapSafe = UniTaskProbe.Observe(() => ok.TapSafe(new Func<int, UniTask>(x => throw thrown), handler));
            Expect.Equal(tapSafe.Outcome, handled, "TapSafe");
            Assert.That(seen, Is.SameAs(thrown), "TapSafe");

            seen = null;
            var of = UniTaskProbe.Observe(() => Result.Of(new Func<UniTask<int>>(() => throw thrown), handler));
            Expect.Equal(of.Outcome, handled, "Result.Of");
            Assert.That(seen, Is.SameAs(thrown), "Result.Of");
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable ----------------------------------------------------------------------------

        [Test]
        public void X1_OrElse_Awaitable_SyncReceiver_ThrowingFallback_Issue58()
        {
            // Async methods in this flavor (unlike the UniTask twins): the fallback's throw faults the task.
            var boom = new InvalidOperationException("boom");
            var r = AwaitableProbe.Observe(() => Result<int, string>.Failure("e").OrElse(new Func<Awaitable<Result<int, string>>>(() => throw boom)));
            Expect.Equal(r.Outcome, Outcome<Result<int, string>>.Faulted(boom), "Result.OrElse(Result, Func<Awaitable<Result>>)");
            var m = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(new Func<Awaitable<Maybe<int>>>(() => throw boom)));
            Expect.Equal(m.Outcome, Outcome<Maybe<int>>.Faulted(boom), "Maybe.OrElse(Maybe, Func<Awaitable<Maybe>>)");
            var mr = AwaitableProbe.Observe(() => Maybe<int>.None.OrElse(new Func<Awaitable<Result<int, string>>>(() => throw boom)));
            Expect.Equal(mr.Outcome, Outcome<Result<int, string>>.Faulted(boom), "Maybe.OrElse(Maybe, Func<Awaitable<Result>>)");

            var calls = 0;
            var ok = AwaitableProbe.Observe(() => Result<int, string>.Success(1).OrElse(() =>
            {
                calls++;
                return ManualAwaitable<Result<int, string>>.Completed(Result<int, string>.Success(2));
            }));
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));
            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void X2_SafeFamilyAndOf_Awaitable_ConvertACanceledCallbackTaskIntoAFailure_Issue59()
        {
            var token = CanceledToken("X2 callback token");
            var canceled = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("OperationCanceledException"));
            Expect.Equal(AwaitableProbe.Observe(() => Result.Of(() => ManualAwaitable<int>.Canceled(token), TypeName)).Outcome, canceled, "Result.Of");
            Expect.Equal(AwaitableProbe.Observe(() => Result<int, string>.Success(1).MapSafe(x => ManualAwaitable<int>.Canceled(token), TypeName)).Outcome, canceled, "MapSafe");
            Expect.Equal(AwaitableProbe.Observe(() => Result<int, string>.Success(1).BindSafe(x => ManualAwaitable<Result<int, string>>.Canceled(token), TypeName)).Outcome, canceled, "BindSafe");
            Expect.Equal(
                AwaitableProbe.Observe(() => Result<int, string>.Success(1).TapSafe(x =>
                {
                    var source = new ManualAwaitable();
                    source.SetCanceled(token);
                    return source.Task;
                }, TypeName)).Outcome,
                canceled,
                "TapSafe");
        }

        [Test]
        public void X3_OrAndCombine_Awaitable_NeverAwaitTheInputsTheyDoNotNeed_Issue60()
        {
            var fallback = new ManualAwaitable<Result<int, string>>();
            var or = AwaitableProbe.Observe(() => Result<int, string>.Success(1).Or(fallback.Task));
            Assert.That(or.CompletedSynchronously, Is.True, "Or completed while the fallback task is still pending");
            Expect.Equal(or.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(1)));

            // ManualAwaitable cannot count awaits (AwaitCount is -1). The unneeded inputs fault instead: an
            // async method that awaited one and was dropped would fault too, and gate 9 reports that on .NET.
            fallback.SetException(new InvalidOperationException("nobody observes this"));

            var a = new ManualAwaitable<Result<int, string>>();
            var b = new ManualAwaitable<Result<int, string>>();
            var combine = AwaitableProbe.Observe(() => Result.CombineValues(a.Task, b.Task));
            a.SetResult(Result<int, string>.Failure("a"));
            Assert.That(combine.IsPending, Is.False, "CombineValues completed while the second task is still pending");
            Expect.Equal(combine.Outcome, Outcome<Result<(int, int), string>>.OfValue(Result<(int, int), string>.Failure("a")));
            b.SetException(new InvalidOperationException("nobody observes this"));

            var c = new ManualAwaitable<Result<int, string>>();
            var d = new ManualAwaitable<Result<int, string>>();
            var combineUnit = AwaitableProbe.Observe(() => Result.Combine(c.Task, d.Task));
            c.SetResult(Result<int, string>.Failure("c"));
            Assert.That(combineUnit.IsPending, Is.False, "Combine completed while the second task is still pending");
            Expect.Equal(combineUnit.Outcome, Outcome<Result<Unit, string>>.OfValue(Result<Unit, string>.Failure("c")));
            d.SetException(new InvalidOperationException("nobody observes this"));
        }

        [Test]
        public void X5_Choose_Awaitable_IsEager_AndMaterializesAList_Issue61()
        {
            var calls = 0;
            var probe = AwaitableProbe.Observe(() => new Maybe<int>[] { 1, Maybe<int>.None, 3 }.Choose(x =>
            {
                calls++;
                return ManualAwaitable<int>.Completed(x * 10);
            }));
            Assert.That(calls, Is.EqualTo(2), "the selector already ran for every value");
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            CollectionAssert.AreEqual(new[] { 10, 30 }, probe.Outcome.Value.ToArray());
            Assert.That(calls, Is.EqualTo(2), "materialized: enumerating again does not run the selector again");
            Assert.That(probe.Outcome.Value, Is.InstanceOf<List<int>>());

            IEnumerable<Maybe<int>> nullSource = null;
            var nul = AwaitableProbe.Observe(() => nullSource.Choose(x => ManualAwaitable<int>.Completed(x)));
            Assert.That(nul.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted), "an argument error comes through the task, not as a throw");
            Assert.That(((ArgumentNullException)nul.Outcome.Exception).ParamName, Is.EqualTo("source"));
        }

        [Test]
        public void X6_AsyncCollections_Awaitable_NullAwaitedSource_ParamNameIsTheParameter_Issue51()
        {
            // Resolved in 1.4.2 by #51 (before: "source" / "dict", the name of a local variable).
            // A1: the error faults the task; it is not thrown to the caller.
            var choose = AwaitableProbe.Observe(() => ManualAwaitable<IEnumerable<Maybe<int>>>.Completed(null).Choose()).Outcome;
            Assert.That(choose.Kind, Is.EqualTo(OutcomeKind.Faulted), "Choose");
            Assert.That(((ArgumentNullException)choose.Exception).ParamName, Is.EqualTo("asyncSource"));
            Assert.That(choose.Exception.Message, Does.StartWith("The awaited sequence was null."));
            var tryFind = AwaitableProbe.Observe(() => ManualAwaitable<IDictionary<int, int>>.Completed(null).TryFind(1)).Outcome;
            Assert.That(tryFind.Kind, Is.EqualTo(OutcomeKind.Faulted), "TryFind");
            Assert.That(((ArgumentNullException)tryFind.Exception).ParamName, Is.EqualTo("asyncDict"));
            Assert.That(tryFind.Exception.Message, Does.StartWith("The awaited dictionary was null."));
        }

        [Test]
        public void X7_Cancellation_Awaitable_TheThrownInstanceIsKept_WhetherOrNotTheMethodHasSuspended_Issue78()
        {
            // X7 does not apply to this flavor: Awaitable rethrows the stored instance in every case.
            var token = CanceledToken("X7 token");
            var thrown = new OperationCanceledException("custom", token);
            Func<int, Awaitable<int>> throwing = x => throw thrown;

            var notSuspended = AwaitableProbe.Observe(() => Result<int, string>.Success(1).Map(throwing));
            Expect.Equal(notSuspended.Outcome, Outcome<Result<int, string>>.Canceled(token));
            Assert.That(notSuspended.Outcome.Exception, Is.SameAs(thrown));

            var source = new ManualAwaitable<Result<int, string>>();
            var suspended = AwaitableProbe.Observe(() => source.Task.Map(throwing));
            source.SetResult(Result<int, string>.Success(1));
            Expect.Equal(suspended.Outcome, Outcome<Result<int, string>>.Canceled(token));
            Assert.That(suspended.Outcome.Exception, Is.SameAs(thrown));

            Exception seen = null;
            Func<Exception, string> handler = e =>
            {
                seen = e;
                return "h";
            };
            var ok = Result<int, string>.Success(1);
            var handled = Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("h"));
            var mapSafe = AwaitableProbe.Observe(() => ok.MapSafe(new Func<int, Awaitable<int>>(x => throw thrown), handler));
            Expect.Equal(mapSafe.Outcome, handled, "MapSafe");
            Assert.That(seen, Is.SameAs(thrown), "MapSafe");
            seen = null;
            var bindSafe = AwaitableProbe.Observe(() => ok.BindSafe(new Func<int, Awaitable<Result<int, string>>>(x => throw thrown), handler));
            Expect.Equal(bindSafe.Outcome, handled, "BindSafe");
            Assert.That(seen, Is.SameAs(thrown), "BindSafe");
            seen = null;
            var tapSafe = AwaitableProbe.Observe(() => ok.TapSafe(new Func<int, Awaitable>(x => throw thrown), handler));
            Expect.Equal(tapSafe.Outcome, handled, "TapSafe");
            Assert.That(seen, Is.SameAs(thrown), "TapSafe");
            seen = null;
            var of = AwaitableProbe.Observe(() => Result.Of(new Func<Awaitable<int>>(() => throw thrown), handler));
            Expect.Equal(of.Outcome, handled, "Result.Of");
            Assert.That(seen, Is.SameAs(thrown), "Result.Of");
        }
#endif
    }
}
