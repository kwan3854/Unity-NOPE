using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Or (docs/testing/behavior-contract.md, sections 6 and 8).
    /// </summary>
    public sealed class OrTests
    {
        [Test]
        public void Or_Maybe_WithValue_ReturnsReceiver()
        {
            Expect.Equal(Maybe<int>.From(10).Or(Maybe<int>.From(20)), Maybe<int>.From(10));
            Expect.Equal(Maybe<int>.From(10).Or(Maybe<int>.None), Maybe<int>.From(10));
        }

        [Test]
        public void Or_Maybe_WithNone_ReturnsFallbackMaybe()
        {
            Expect.Equal(Maybe<int>.None.Or(Maybe<int>.From(20)), Maybe<int>.From(20));
            Expect.Equal(Maybe<int>.None.Or(Maybe<int>.None), Maybe<int>.None);
        }

        [Test]
        public void Or_Value_WithValue_ReturnsReceiver()
        {
            Expect.Equal(Maybe<int>.From(30).Or(40), Maybe<int>.From(30));
            Expect.Equal(Maybe<string>.From("keep").Or((string)null), Maybe<string>.From("keep"));
        }

        [Test]
        public void Or_Value_WithNone_ReturnsMaybeFromFallbackValue()
        {
            Expect.Equal(Maybe<int>.None.Or(40), Maybe<int>.From(40));
            Expect.Equal(Maybe<int>.None.Or(0), Maybe<int>.From(0));
            Expect.Equal(Maybe<string>.None.Or("fallback"), Maybe<string>.From("fallback"));
        }

        [Test]
        public void Or_Value_WithNoneAndNullFallback_ProducesNone_X4_Issue62()
        {
            Expect.Equal(Maybe<string>.None.Or((string)null), Maybe<string>.None);
            Expect.Equal(Maybe<int?>.None.Or((int?)null), Maybe<int?>.None);
        }
    }
}
