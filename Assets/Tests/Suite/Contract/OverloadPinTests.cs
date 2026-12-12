using System;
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
    /// Overload pins (#91, positioning.md §7.3 rule 7): no overload may let an error argument compete with a delegate in
    /// the same position, so Ensure with an error factory is EnsureWith, the factory of ToResult is ToResultWith (#81),
    /// and SuccessIf and FailureIf have no factory overload. Each call is wrapped in Pin&lt;T&gt; with the return type of the
    /// overload it must bind to, so this file stops compiling when a later overload takes a call over, and the
    /// assertions check that the error is the argument itself: null, default, an enum, a struct, or a delegate that is
    /// stored and never invoked. A factory overload with the same name as the error overload would win for an error
    /// type that is a delegate (Func&lt;E&gt; is more specific than E) and rebind these calls silently.
    /// </summary>
    public sealed class OverloadPinTests
    {
        private enum Code
        {
            None,
            NotFound,
        }

        private readonly struct Problem
        {
            public Problem(int id)
            {
                Id = id;
            }

            public int Id { get; }
        }

        private static T Pin<T>(T value) => value;

        // ---- Ensure: the error argument is the error, for every kind of error type --------------------------------

        [Test]
        public void Ensure_NullAndDefaultError_OfAStringError_BindToTheErrorOverload()
        {
            var ok = Result<int, string>.Success(1);

            Expect.Equal(Pin<Result<int, string>>(ok.Ensure(x => false, null)), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, string>>(ok.Ensure(x => false, default)), Result<int, string>.Failure(null));
        }

        [Test]
        public void Ensure_DefaultError_OfAnEnumOrAStructError_BindsToTheErrorOverload()
        {
            var code = Result<int, Code>.Success(1);
            var problem = Result<int, Problem>.Success(1);

            Expect.Equal(Pin<Result<int, Code>>(code.Ensure(x => false, default)), Result<int, Code>.Failure(Code.None));
            Expect.Equal(Pin<Result<int, Code>>(code.Ensure(x => false, Code.NotFound)), Result<int, Code>.Failure(Code.NotFound));
            Expect.Equal(Pin<Result<int, Problem>>(problem.Ensure(x => false, default)), Result<int, Problem>.Failure(default));
            Expect.Equal(Pin<Result<int, Problem>>(problem.Ensure(x => false, new Problem(7))), Result<int, Problem>.Failure(new Problem(7)));
        }

        [Test]
        public void Ensure_ADelegateError_IsStoredAsTheError_AndNeverInvoked()
        {
            var invoked = 0;
            Func<string> error = () =>
            {
                invoked++;
                return "built";
            };
            var ok = Result<int, Func<string>>.Success(1);

            var stored = Pin<Result<int, Func<string>>>(ok.Ensure(x => false, error));
            var lambda = Pin<Result<int, Func<string>>>(ok.Ensure(x => false, () => "a lambda is an error too"));
            var none = Pin<Result<int, Func<string>>>(ok.Ensure(x => false, null));

            Assert.That(stored.Error, Is.SameAs(error));
            Assert.That(lambda.Error(), Is.EqualTo("a lambda is an error too"));
            Assert.That(none.IsFailure && none.Error == null, Is.True);
            Assert.That(invoked, Is.EqualTo(0), "Ensure invoked an error that is a delegate");
        }

        [Test]
        public void EnsureWith_ADelegateErrorType_TheFactorysResultIsTheError()
        {
            var invoked = 0;
            Func<string> error = () =>
            {
                invoked++;
                return "built";
            };
            var ok = Result<int, Func<string>>.Success(1);

            var built = Pin<Result<int, Func<string>>>(ok.EnsureWith(x => false, x => error));

            Assert.That(built.Error, Is.SameAs(error));
            Assert.That(invoked, Is.EqualTo(0), "EnsureWith invoked the error its factory built");
            Expect.Equal(Pin<Result<int, string>>(Result<int, string>.Success(1).EnsureWith(x => false, x => null)), Result<int, string>.Failure(null));
        }

        // ---- ToResult, SuccessIf, FailureIf: the same forms ---------------------------------------------------

        [Test]
        public void ToResult_NullDefaultEnumStructAndDelegateErrors_BindToTheErrorOverload()
        {
            var invoked = 0;
            Func<string> error = () =>
            {
                invoked++;
                return "built";
            };
            var none = Maybe<int>.None;

            Expect.Equal(Pin<Result<int, string>>(none.ToResult((string)null)), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, string>>(none.ToResult(default(string))), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, Code>>(none.ToResult(default(Code))), Result<int, Code>.Failure(Code.None));
            Expect.Equal(Pin<Result<int, Problem>>(none.ToResult(default(Problem))), Result<int, Problem>.Failure(default));
            Assert.That(Pin<Result<int, Func<string>>>(none.ToResult(error)).Error, Is.SameAs(error));
            Assert.That(Pin<Result<int, Func<string>>>(none.ToResult<int, Func<string>>(() => "a lambda")).Error(), Is.EqualTo("a lambda"));
            Assert.That(invoked, Is.EqualTo(0), "ToResult invoked an error that is a delegate");
        }

        [Test]
        public void SuccessIfAndFailureIf_NullDefaultEnumStructAndDelegateErrors_BindToTheErrorOverload()
        {
            var invoked = 0;
            Func<string> error = () =>
            {
                invoked++;
                return "built";
            };

            Expect.Equal(Pin<Result<int, string>>(Result.SuccessIf(false, 1, (string)null)), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, string>>(Result.FailureIf(true, 1, default(string))), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, Code>>(Result.SuccessIf(() => false, 1, default(Code))), Result<int, Code>.Failure(Code.None));
            Expect.Equal(Pin<Result<int, Problem>>(Result.FailureIf(() => true, 1, default(Problem))), Result<int, Problem>.Failure(default));
            Assert.That(Pin<Result<int, Func<string>>>(Result.SuccessIf(false, 1, error)).Error, Is.SameAs(error));
            Assert.That(Pin<Result<int, Func<string>>>(Result.FailureIf(true, 1, error)).Error, Is.SameAs(error));
            Assert.That(Pin<Result<int, Func<string>>>(Result.SuccessIf(() => false, 1, error)).Error, Is.SameAs(error));
            Assert.That(Pin<Result<int, Func<string>>>(Result.FailureIf(() => true, 1, error)).Error, Is.SameAs(error));
            Assert.That(invoked, Is.EqualTo(0), "SuccessIf or FailureIf invoked an error that is a delegate");
        }

        // ---- the synchronous parity operators bind to themselves ------------------------------------------------

        [Test]
        public void ParityOperators_WithSynchronousCallbacks_BindToTheSynchronousOverloads()
        {
            var ok = Result<int, string>.Success(1);
            var err = Result<int, string>.Failure("e1");
            var seen = "";

            Expect.Equal(Pin<Result<int, string>>(err.TapError(e => seen = e)), err);
            Expect.Equal(Pin<Result<int, string>>(ok.Check(x => Result<string, string>.Failure("rejected"))), Result<int, string>.Failure("rejected"));
            Expect.Equal(Pin<Result<int, string>>(ok.EnsureWith(x => false, x => "e" + x)), Result<int, string>.Failure("e1"));
            Assert.That(Pin<int>(ok.GetValueOrDefault()), Is.EqualTo(1));
            Assert.That(seen, Is.EqualTo("e1"));
        }

        [Test]
        public void GetValueOrDefault_OfAResultOfAMaybe_AndOfAMaybeOfAResult_EachTakeTheirReceiversOwn()
        {
            var resultOfMaybe = Result<Maybe<int>, string>.Success(Maybe<int>.From(3));
            var maybeOfResult = Maybe<Result<int, string>>.From(Result<int, string>.Success(3));

            Expect.Equal(Pin<Maybe<int>>(resultOfMaybe.GetValueOrDefault()), Maybe<int>.From(3));
            Expect.Equal(Pin<Result<int, string>>(maybeOfResult.GetValueOrDefault()), Result<int, string>.Success(3));
            Expect.Equal(Pin<Maybe<int>>(Result<Maybe<int>, string>.Failure("e").GetValueOrDefault()), Maybe<int>.None);
        }

        // ---- the state-passing overloads (#81): the state, the callbacks and the error each stay in their place ------

        [Test]
        public void EnsureState_NullDefaultEnumStructAndDelegateErrors_AreTheError_NeverTheStateOrAFactory()
        {
            var invoked = 0;
            Func<string> error = () =>
            {
                invoked++;
                return "built";
            };
            var ok = Result<int, string>.Success(1);

            Expect.Equal(Pin<Result<int, string>>(ok.Ensure("state", (x, s) => false, null)), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, string>>(ok.Ensure("state", (x, s) => false, default)), Result<int, string>.Failure(null));
            Expect.Equal(Pin<Result<int, string>>(ok.Ensure("state", (x, s) => false, "error")), Result<int, string>.Failure("error"));
            Expect.Equal(Pin<Result<int, Code>>(Result<int, Code>.Success(1).Ensure(Code.NotFound, (x, s) => false, default)), Result<int, Code>.Failure(Code.None));
            Expect.Equal(Pin<Result<int, Problem>>(Result<int, Problem>.Success(1).Ensure(new Problem(1), (x, s) => false, default)), Result<int, Problem>.Failure(default));
            Assert.That(Pin<Result<int, Func<string>>>(Result<int, Func<string>>.Success(1).Ensure(error, (x, s) => false, error)).Error, Is.SameAs(error));
            Assert.That(invoked, Is.EqualTo(0), "Ensure invoked an error or a state that is a delegate");
        }

        [Test]
        public void StateOverloads_ADelegateOrATokenState_IsPassedToTheCallback_NeverInvoked()
        {
            var invoked = 0;
            Func<int, int> twice = x =>
            {
                invoked++;
                return x * 2;
            };
            var ok = Result<int, string>.Success(3);
            var token = CancelTokens.Create("state");

            Expect.Equal(Pin<Result<Func<int, int>, string>>(ok.Map(twice, (x, f) => f)), Result<Func<int, int>, string>.Success(twice));
            Assert.That(invoked, Is.EqualTo(0), "Map invoked a state that is a delegate");
            Expect.Equal(Pin<Result<int, string>>(ok.Map(twice, (x, f) => f(x))), Result<int, string>.Success(6));
            Expect.Equal(Pin<Result<bool, string>>(ok.Map(token, (x, t) => t == token)), Result<bool, string>.Success(true));
            Expect.Equal(Pin<Maybe<bool>>(Maybe<int>.From(3).Map(token, (x, t) => t == token)), Maybe<bool>.From(true));
        }

        [Test]
        public void ToResultWith_AStateOfTheErrorType_IsTheFactorysArgument_AndToResultKeepsItsCalls()
        {
            var none = Maybe<int>.None;
            Func<string> error = () => "built";

            Expect.Equal(Pin<Result<int, string>>(none.ToResultWith("state", s => s + "!")), Result<int, string>.Failure("state!"));
            Expect.Equal(Pin<Result<int, string>>(none.ToResultWith<int, string, string>(null, s => "factory")), Result<int, string>.Failure("factory"));
            Assert.That(Pin<Result<int, Func<string>>>(none.ToResult(error)).Error, Is.SameAs(error));
            Expect.Equal(Pin<Result<int, string>>(none.ToResult("error")), Result<int, string>.Failure("error"));
        }

#if NOPE_UNITASK
        // ---- UniTask -----------------------------------------------------------------------------

        [Test]
        public void ParityOperators_UniTask_BindToTheOverloadOfTheirArguments()
        {
            var ok = Result<int, string>.Success(1);
            var err = Result<int, string>.Failure("e1");

            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(err.TapError(e => ManualUniTask.Completed()))), err);
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Result<int, string>>.Completed(err).TapError(e => { }))), err);
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ok.Check(x => ManualUniTask<Result<string, string>>.Completed(Result<string, string>.Failure("rejected"))))),
                Result<int, string>.Failure("rejected"));
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Result<int, string>>.Completed(ok).Check(x => Result<string, string>.Success("kept")))), ok);
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Result<int, string>>.Completed(ok).Ensure(x => false, null))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Result<int, string>>.Completed(ok).Ensure(x => false, default))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Result<int, string>>.Completed(ok).EnsureWith(x => false, x => null))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<UniTask<Result<int, string>>>(ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ToResult(default(string)))),
                Result<int, string>.Failure(null));
        }

        private static T Done<T>(UniTask<T> task)
        {
            var probe = UniTaskProbe.Observe(() => task);
            Assert.That(probe.CompletedSynchronously, Is.True, "the call did not complete with completed inputs");
            return probe.Outcome.Value;
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void ParityOperators_Awaitable_BindToTheOverloadOfTheirArguments()
        {
            var ok = Result<int, string>.Success(1);
            var err = Result<int, string>.Failure("e1");

            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(err.TapError(e => ManualAwaitable.Completed()))), err);
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Result<int, string>>.Completed(err).TapError(e => { }))), err);
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ok.Check(x => ManualAwaitable<Result<string, string>>.Completed(Result<string, string>.Failure("rejected"))))),
                Result<int, string>.Failure("rejected"));
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Result<int, string>>.Completed(ok).Check(x => Result<string, string>.Success("kept")))), ok);
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Result<int, string>>.Completed(ok).Ensure(x => false, null))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Result<int, string>>.Completed(ok).Ensure(x => false, default))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Result<int, string>>.Completed(ok).EnsureWith(x => false, x => null))),
                Result<int, string>.Failure(null));
            Expect.Equal(Done(Pin<Awaitable<Result<int, string>>>(ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ToResult(default(string)))),
                Result<int, string>.Failure(null));
        }

        private static T Done<T>(Awaitable<T> task)
        {
            var probe = AwaitableProbe.Observe(() => task);
            Assert.That(probe.CompletedSynchronously, Is.True, "the call did not complete with completed inputs");
            return probe.Outcome.Value;
        }
#endif
    }
}
