#if NOPE_UNITASK
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Regression
{
    /// <summary>
    /// #82: a receiver UniTask that was already awaited is undefined input, and the synchronous fast path keeps what the
    /// async methods of 1.6.0 do with it. A pooled source of UniTask throws InvalidOperationException when the status of
    /// a task whose result it has already given is read. The fast path reads that status inside its try, as the async
    /// method's await reads it inside the method, so the exception faults the returned task instead of being thrown at the
    /// call, and no callback runs. Each receiver comes from AutoResetUniTaskCompletionSource, a pooled source, and is
    /// awaited once before the call. For the state overloads of #105 and #212 a second receiver, whose every status read
    /// throws a new instance, also checks that the status is read once and that its exception faults the returned task:
    /// the forwarded entries (#105) run no callback inside their try, so only that shows a catch that was lost.
    /// The test runs against the fast path (tests/NOPE.Tests; Unity's Mono and IL2CPP) and against the async methods as
    /// CoreCLR compiles them (tests/NOPE.Tests.NoFastPath): both give this outcome. Every faulted task is observed.
    /// </summary>
    public class Issue82_ConsumedReceiverTests
    {
        private sealed class Calls
        {
            public int Count;

            public T Return<T>(T value)
            {
                Count++;
                return value;
            }

            public void Act() => Count++;
        }

        private static UniTask<T> Consumed<T>(T value)
        {
            var source = AutoResetUniTaskCompletionSource<T>.Create();
            var task = source.Task;
            source.TrySetResult(value);
            task.GetAwaiter().GetResult();
            return task;
        }

        /// <summary>
        /// A receiver whose status read throws a new InvalidOperationException every time, as a consumed pooled source does,
        /// and that keeps the first one: the code under test must read the status once and fault the returned task with
        /// that instance, as the async method's single await does.
        /// </summary>
        private sealed class ThrowingStatus<T> : IUniTaskSource<T>
        {
            public int Reads;
            public Exception First;

            public UniTask<T> Task => new UniTask<T>(this, 0);

            public UniTaskStatus GetStatus(short token)
            {
                Reads++;
                var exception = new InvalidOperationException("status read " + Reads);
                First ??= exception;
                throw exception;
            }

            public UniTaskStatus UnsafeGetStatus() => UniTaskStatus.Succeeded;

            public void OnCompleted(Action<object> continuation, object state, short token) =>
                throw new InvalidOperationException("OnCompleted on a receiver whose status read throws");

            public T GetResult(short token) => throw new InvalidOperationException("GetResult on a receiver whose status read throws");

            void IUniTaskSource.GetResult(short token) => GetResult(token);
        }

        private static void FaultsWithTheStatusException<T>(
            string overload, Calls calls, Func<UniTask<Result<int, string>>, UniTask<T>> call)
        {
            var receiver = new ThrowingStatus<Result<int, string>>();
            UniTask<T> task;
            try
            {
                task = call(receiver.Task);
            }
            catch (Exception e)
            {
                Assert.Fail(overload + ": threw at the call (A1, #58): " + e);
                return;
            }

            Assert.That(receiver.Reads, Is.EqualTo(1), overload + ": status reads of the receiver (A5)");
            var thrown = Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().GetResult(), overload);
            Assert.That(thrown, Is.SameAs(receiver.First), overload + ": the exception of the status read");
            Assert.That(calls.Count, Is.Zero, overload + ": called back");
        }

        private static void FaultsWithoutCallingBack<T>(string overload, Calls calls, Func<UniTask<T>> call)
        {
            UniTask<T> task;
            try
            {
                task = call();
            }
            catch (Exception e)
            {
                Assert.Fail(overload + ": threw at the call (A1, #58): " + e);
                return;
            }

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Faulted), overload);
            Assert.Throws<InvalidOperationException>(() => task.GetAwaiter().GetResult(), overload);
            Assert.That(calls.Count, Is.Zero, overload + ": called back");
        }

        [Test]
        public void AReceiverThatWasAlreadyAwaited_FaultsTheReturnedTask_WithoutCallingBack_ForEveryFastPathOverload()
        {
            var c = new Calls();
            var success = Result<int, string>.Success(3);
            var value = Maybe<int>.From(3);

            FaultsWithoutCallingBack("Result.Map", c, () => Consumed(success).Map(x => c.Return(x + 1)));
            FaultsWithoutCallingBack("Result.Bind", c, () => Consumed(success).Bind(x => c.Return(Result<int, string>.Success(x))));
            FaultsWithoutCallingBack("Result.Ensure", c, () => Consumed(success).Ensure(x => c.Return(x > 0), "ensured"));
            FaultsWithoutCallingBack("Result.Tap(Action<T>)", c, () => Consumed(success).Tap(x => c.Act()));
            FaultsWithoutCallingBack("Result.Tap(Action)", c, () => Consumed(success).Tap(() => c.Act()));
            FaultsWithoutCallingBack("Result.MapError", c, () => Consumed(success).MapError(e => c.Return(e.Length)));
            FaultsWithoutCallingBack("Result.Match", c, () => Consumed(success).Match(x => c.Return(x), e => c.Return(-1)));
            FaultsWithoutCallingBack("Result.OrElse", c, () => Consumed(success).OrElse(() => c.Return(Result<int, string>.Success(7))));
            FaultsWithoutCallingBack("Result.Finally", c, () => Consumed(success).Finally(r => c.Return(r.IsSuccess)));
            // #91: a failed receiver for TapError, whose action runs on a failure.
            FaultsWithoutCallingBack("Result.TapError", c, () => Consumed(Result<int, string>.Failure("e1")).TapError(e => c.Act()));
            FaultsWithoutCallingBack("Result.Check", c, () => Consumed(success).Check(x => c.Return(Result<int, string>.Success(x))));
            FaultsWithoutCallingBack("Result.EnsureWith", c, () => Consumed(success).EnsureWith(x => c.Return(false), x => c.Return("not ensured")));
            FaultsWithoutCallingBack("Result.Bind with an async binder", c,
                () => Consumed(success).Bind(x => c.Return(UniTask.FromResult(Result<int, string>.Success(x)))));
            FaultsWithoutCallingBack("Result.MapSafe with an async selector", c,
                () => Consumed(success).MapSafe(x => c.Return(UniTask.FromResult(x)), e => c.Return("handled")));
            FaultsWithoutCallingBack("Result.BindSafe with an async binder", c,
                () => Consumed(success).BindSafe(x => c.Return(UniTask.FromResult(Result<int, string>.Success(x))), e => c.Return("handled")));

            // #212 and #105: the state overloads with a task receiver. With a synchronous callback the entry runs it
            // inside its try; with an asynchronous one it forwards the receiver's value, so only the status read of a
            // consumed receiver reaches its catch.
            FaultsWithoutCallingBack("Result.Map(state, selector)", c, () => Consumed(success).Map(c, static (x, cc) => cc.Return(x + 1)));
            FaultsWithoutCallingBack("Result.Bind(state, binder)", c,
                () => Consumed(success).Bind(c, static (x, cc) => cc.Return(Result<int, string>.Success(x))));
            FaultsWithoutCallingBack("Result.Ensure(state, predicate)", c, () => Consumed(success).Ensure(c, static (x, cc) => cc.Return(x > 0), "ensured"));
            FaultsWithoutCallingBack("Result.Tap(state, action)", c, () => Consumed(success).Tap(c, static (x, cc) => cc.Act()));
            FaultsWithoutCallingBack("Result.Match(state, onSuccess, onFailure)", c,
                () => Consumed(success).Match(c, static (x, cc) => cc.Return(x), static (e, cc) => cc.Return(-1)));
            FaultsWithoutCallingBack("Result.Map(state, asyncSelector)", c,
                () => Consumed(success).Map(c, static (x, cc) => cc.Return(UniTask.FromResult(x + 1))));
            FaultsWithoutCallingBack("Result.Bind(state, asyncBinder)", c,
                () => Consumed(success).Bind(c, static (x, cc) => cc.Return(UniTask.FromResult(Result<int, string>.Success(x)))));
            FaultsWithoutCallingBack("Result.Ensure(state, predicateAsync)", c,
                () => Consumed(success).Ensure(c, static (x, cc) => cc.Return(UniTask.FromResult(x > 0)), "ensured"));
            FaultsWithoutCallingBack("Result.Tap(state, asyncAction)", c,
                () => Consumed(success).Tap(c, static (x, cc) => cc.Return(UniTask.CompletedTask)));
            FaultsWithoutCallingBack("Result.Match(state, onSuccessAsync, onFailureAsync)", c,
                () => Consumed(success).Match(c, static (x, cc) => cc.Return(UniTask.FromResult(x)), static (e, cc) => cc.Return(UniTask.FromResult(-1))));

            FaultsWithoutCallingBack("Maybe.Map", c, () => Consumed(value).Map(x => c.Return(x + 1)));
            FaultsWithoutCallingBack("Maybe.Bind", c, () => Consumed(value).Bind(x => c.Return(Maybe<int>.From(x))));
            FaultsWithoutCallingBack("Maybe.Tap", c, () => Consumed(value).Tap(x => c.Act()));
            FaultsWithoutCallingBack("Maybe.Match", c, () => Consumed(value).Match(x => c.Return(x), () => c.Return(-1)));
            FaultsWithoutCallingBack("Maybe.OrElse(Func<Maybe>)", c, () => Consumed(value).OrElse(() => c.Return(Maybe<int>.From(7))));
            FaultsWithoutCallingBack("Maybe.OrElse(Func<Result>)", c, () => Consumed(value).OrElse(() => c.Return(Result<int, string>.Failure("none"))));
            FaultsWithoutCallingBack("Maybe.Finally", c, () => Consumed(value).Finally(m => c.Act()));

            // The forwarded entries (#105) and the entries with a synchronous callback (#212): the status is read once and
            // its exception is the one the returned task gives. An entry that lost its catch would hand the receiver to its
            // core, whose await reads the status a second time.
            FaultsWithTheStatusException("Result.Map(state, selector)", c, r => r.Map(c, static (x, cc) => cc.Return(x + 1)));
            FaultsWithTheStatusException("Result.Bind(state, binder)", c,
                r => r.Bind(c, static (x, cc) => cc.Return(Result<int, string>.Success(x))));
            FaultsWithTheStatusException("Result.Ensure(state, predicate)", c, r => r.Ensure(c, static (x, cc) => cc.Return(x > 0), "ensured"));
            FaultsWithTheStatusException("Result.Tap(state, action)", c, r => r.Tap(c, static (x, cc) => cc.Act()));
            FaultsWithTheStatusException("Result.Match(state, onSuccess, onFailure)", c,
                r => r.Match(c, static (x, cc) => cc.Return(x), static (e, cc) => cc.Return(-1)));
            FaultsWithTheStatusException("Result.Map(state, asyncSelector)", c,
                r => r.Map(c, static (x, cc) => cc.Return(UniTask.FromResult(x + 1))));
            FaultsWithTheStatusException("Result.Bind(state, asyncBinder)", c,
                r => r.Bind(c, static (x, cc) => cc.Return(UniTask.FromResult(Result<int, string>.Success(x)))));
            FaultsWithTheStatusException("Result.Ensure(state, predicateAsync)", c,
                r => r.Ensure(c, static (x, cc) => cc.Return(UniTask.FromResult(x > 0)), "ensured"));
            FaultsWithTheStatusException("Result.Tap(state, asyncAction)", c, r => r.Tap(c, static (x, cc) => cc.Return(UniTask.CompletedTask)));
            FaultsWithTheStatusException("Result.Match(state, onSuccessAsync, onFailureAsync)", c,
                r => r.Match(c, static (x, cc) => cc.Return(UniTask.FromResult(x)), static (e, cc) => cc.Return(UniTask.FromResult(-1))));
        }
    }
}
#endif
