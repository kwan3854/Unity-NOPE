using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.OrElse (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class OrElseTests
    {
        [Test]
        public void OrElse_Maybe_WithValue_ReturnsReceiverAndDoesNotInvokeFallback()
        {
            var maybe = Maybe<int>.From(42);
            var trace = new Trace();

            var result = maybe.OrElse(() =>
            {
                trace.Add("fallback");
                return Maybe<int>.From(100);
            });

            Expect.Equal(result, maybe);
            Assert.That(trace.Count, Is.EqualTo(0));
        }

        [Test]
        public void OrElse_Maybe_WithNone_InvokesFallbackOnceAndReturnsItsResult()
        {
            var valueTrace = new Trace();
            var fallbackValue = Maybe<int>.None.OrElse(() =>
            {
                valueTrace.Add("fallback");
                return Maybe<int>.From(100);
            });

            Expect.Equal(fallbackValue, Maybe<int>.From(100));
            Assert.That(valueTrace.ToString(), Is.EqualTo("[fallback()]"));

            var noneTrace = new Trace();
            var fallbackNone = Maybe<int>.None.OrElse(() =>
            {
                noneTrace.Add("fallback");
                return Maybe<int>.None;
            });

            Expect.Equal(fallbackNone, Maybe<int>.None);
            Assert.That(noneTrace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Maybe_NullFallback_ThrowsNullReferenceOnlyWhenNone()
        {
            Func<Maybe<int>> nullFallback = null;

            Expect.Equal(Maybe<int>.From(42).OrElse(nullFallback), Maybe<int>.From(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.OrElse(nullFallback));
        }

        [Test]
        public void OrElse_Maybe_FallbackThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("orElse maybe boom");
            var trace = new Trace();
            Func<Maybe<int>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.OrElse(fallback));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Result_WithValue_ReturnsSuccessAndDoesNotInvokeFallback()
        {
            var trace = new Trace();

            var result = Maybe<int>.From(42).OrElse(() =>
            {
                trace.Add("fallback");
                return Result<int, string>.Failure("Error");
            });

            Expect.Equal(result, Result<int, string>.Success(42));
            Assert.That(trace.Count, Is.EqualTo(0));

            var payload = new object();
            var refResult = Maybe<object>.From(payload).OrElse(() => Result<object, string>.Failure("Error"));
            Assert.That(refResult.IsSuccess, Is.True);
            Assert.That(refResult.Value, Is.SameAs(payload));
        }

        [Test]
        public void OrElse_Result_WithNone_InvokesFallbackOnceAndReturnsItsResult()
        {
            var failureTrace = new Trace();
            var failureResult = Maybe<int>.None.OrElse(() =>
            {
                failureTrace.Add("fallback");
                return Result<int, string>.Failure("Error");
            });

            Expect.Equal(failureResult, Result<int, string>.Failure("Error"));
            Assert.That(failureTrace.ToString(), Is.EqualTo("[fallback()]"));

            var successTrace = new Trace();
            var successResult = Maybe<int>.None.OrElse(() =>
            {
                successTrace.Add("fallback");
                return Result<int, string>.Success(100);
            });

            Expect.Equal(successResult, Result<int, string>.Success(100));
            Assert.That(successTrace.ToString(), Is.EqualTo("[fallback()]"));
        }

        [Test]
        public void OrElse_Result_NullFallback_ThrowsNullReferenceOnlyWhenNone()
        {
            Func<Result<int, string>> nullFallback = null;

            Expect.Equal(Maybe<int>.From(42).OrElse(nullFallback), Result<int, string>.Success(42));
            Assert.Throws<NullReferenceException>(() => Maybe<int>.None.OrElse(nullFallback));
        }

        [Test]
        public void OrElse_Result_FallbackThrows_PropagatesSameExceptionInstance()
        {
            var boom = new InvalidOperationException("orElse result boom");
            var trace = new Trace();
            Func<Result<int, string>> fallback = () =>
            {
                trace.Add("fallback");
                throw boom;
            };

            var thrown = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.OrElse(fallback));

            Assert.That(thrown, Is.SameAs(boom));
            Assert.That(trace.ToString(), Is.EqualTo("[fallback()]"));
        }
    }
}
