using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.ToResult (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class ToResultTests
    {
        [Test]
        public void ToResult_WithValue_ReturnsSuccessWithOriginalValue()
        {
            Expect.Equal(Maybe<int>.From(42).ToResult("No value"), Result<int, string>.Success(42));
            Expect.Equal(Maybe<int>.From(0).ToResult("No value"), Result<int, string>.Success(0));
            Expect.Equal(Maybe<string>.From("Hello").ToResult(404), Result<string, int>.Success("Hello"));
            Expect.Equal(Maybe<int>.From(42).ToResult(new InvalidOperationException("unused")), Result<int, InvalidOperationException>.Success(42));
            Expect.Equal(Maybe<int?>.From(42).ToResult("No value"), Result<int?, string>.Success(42));

            var item = new ReferenceItem(42);
            var refResult = Maybe<ReferenceItem>.From(item).ToResult("No value");
            Assert.That(refResult.IsSuccess, Is.True);
            Assert.That(refResult.Value, Is.SameAs(item));
        }

        [Test]
        public void ToResult_WithNone_ReturnsFailureWithGivenError()
        {
            Expect.Equal(Maybe<int>.None.ToResult("No value"), Result<int, string>.Failure("No value"));
            Expect.Equal(Maybe<string>.None.ToResult(404), Result<string, int>.Failure(404));
            Expect.Equal(Maybe<int>.None.ToResult((string)null), Result<int, string>.Failure(null));
            Expect.Equal(Maybe<int?>.From(null).ToResult("No value"), Result<int?, string>.Failure("No value"));
            Expect.Equal(Maybe<int?>.None.ToResult("No value"), Result<int?, string>.Failure("No value"));
            Expect.Equal(Maybe<ReferenceItem>.None.ToResult("No value"), Result<ReferenceItem, string>.Failure("No value"));

            var error = new InvalidOperationException("No value");
            var complexResult = Maybe<int>.None.ToResult(error);
            Assert.That(complexResult.IsFailure, Is.True);
            Assert.That(complexResult.Error, Is.SameAs(error));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void ToResult_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var ok = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).ToResult("No value"));
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var fail = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).ToResult("No value"));
            Assert.That(fail.CompletedSynchronously, Is.True);
            Expect.Equal(fail.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("No value")));

            var differentTypesOk = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("Hello")).ToResult(404));
            Assert.That(differentTypesOk.CompletedSynchronously, Is.True);
            Expect.Equal(differentTypesOk.Outcome, Outcome<Result<string, int>>.OfValue(Result<string, int>.Success("Hello")));

            var differentTypesFail = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.None).ToResult(404));
            Assert.That(differentTypesFail.CompletedSynchronously, Is.True);
            Expect.Equal(differentTypesFail.Outcome, Outcome<Result<string, int>>.OfValue(Result<string, int>.Failure(404)));
        }

        [Test]
        public void ToResult_UniTask_PendingInputs_AwaitedAtMostOnce_AndPreservesErrorAndValueIdentity()
        {
            var item = new ReferenceItem(42);
            var okSource = new ManualUniTask<Maybe<ReferenceItem>>();
            var okProbe = UniTaskProbe.Observe(() => okSource.Task.ToResult(new InvalidOperationException("unused")));
            Assert.That(okProbe.IsPending, Is.True);
            okSource.SetResult(Maybe<ReferenceItem>.From(item));
            Assert.That(okProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(okProbe.Outcome.Value.IsSuccess, Is.True);
            Assert.That(okProbe.Outcome.Value.Value, Is.SameAs(item));
            Assert.That(okSource.AwaitCount, Is.EqualTo(1));

            var error = new InvalidOperationException("No value");
            var failSource = new ManualUniTask<Maybe<int>>();
            var failProbe = UniTaskProbe.Observe(() => failSource.Task.ToResult(error));
            Assert.That(failProbe.IsPending, Is.True);
            failSource.SetResult(Maybe<int>.None);
            Assert.That(failProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(failProbe.Outcome.Value.IsFailure, Is.True);
            Assert.That(failProbe.Outcome.Value.Error, Is.SameAs(error));
            Assert.That(failSource.AwaitCount, Is.EqualTo(1));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void ToResult_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var ok = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).ToResult("No value"));
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));

            var fail = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).ToResult("No value"));
            Assert.That(fail.CompletedSynchronously, Is.True);
            Expect.Equal(fail.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Failure("No value")));

            var differentTypesOk = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("Hello")).ToResult(404));
            Assert.That(differentTypesOk.CompletedSynchronously, Is.True);
            Expect.Equal(differentTypesOk.Outcome, Outcome<Result<string, int>>.OfValue(Result<string, int>.Success("Hello")));

            var differentTypesFail = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.None).ToResult(404));
            Assert.That(differentTypesFail.CompletedSynchronously, Is.True);
            Expect.Equal(differentTypesFail.Outcome, Outcome<Result<string, int>>.OfValue(Result<string, int>.Failure(404)));
        }

        [Test]
        public void ToResult_Awaitable_PendingInputs_AwaitedAtMostOnce_AndPreservesErrorAndValueIdentity()
        {
            var item = new ReferenceItem(42);
            var okSource = new ManualAwaitable<Maybe<ReferenceItem>>();
            var okProbe = AwaitableProbe.Observe(() => okSource.Task.ToResult(new InvalidOperationException("unused")));
            Assert.That(okProbe.IsPending, Is.True);
            okSource.SetResult(Maybe<ReferenceItem>.From(item));
            Assert.That(okProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(okProbe.Outcome.Value.IsSuccess, Is.True);
            Assert.That(okProbe.Outcome.Value.Value, Is.SameAs(item));

            var error = new InvalidOperationException("No value");
            var failSource = new ManualAwaitable<Maybe<int>>();
            var failProbe = AwaitableProbe.Observe(() => failSource.Task.ToResult(error));
            Assert.That(failProbe.IsPending, Is.True);
            failSource.SetResult(Maybe<int>.None);
            Assert.That(failProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(failProbe.Outcome.Value.IsFailure, Is.True);
            Assert.That(failProbe.Outcome.Value.Error, Is.SameAs(error));
        }
#endif

        private sealed class ReferenceItem
        {
            public ReferenceItem(int value)
            {
                Value = value;
            }

            public int Value { get; }
        }
    }
}
