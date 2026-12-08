using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.ToResult (docs/testing/behavior-contract.md, section 6).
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
