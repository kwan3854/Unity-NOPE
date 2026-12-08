using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Choice (test-architecture.md, section 6): Or keeps an on-path receiver and otherwise gives the fallback, and is
    /// associative. Result.Or has no right identity: Failure(e1).Or(Failure(e2)) is Failure(e2). OrElse(f) is Or(f()),
    /// and runs f only when the receiver is off-path.
    /// </summary>
    public sealed class ChoiceLawTests
    {
        [Test]
        public void Choice_ResultOr_ASuccessReceiverIsKept()
        {
            Property.Check(Gens.Int, LawInputs.ResultIntStr, (x, fallback) =>
                Expect.Equal(Result<int, string>.Success(x).Or(fallback), Result<int, string>.Success(x)))
                .AssertInputs(0xF0F5F176A643713FUL);
        }

        [Test]
        public void Choice_ResultOr_AFailureReceiverGivesTheFallback()
        {
            Property.Check(Gens.Str, LawInputs.ResultIntStr, (e, fallback) =>
                Expect.Equal(Result<int, string>.Failure(e).Or(fallback), fallback))
                .AssertInputs(0x02F4899DAABC5160UL);
        }

        [Test]
        public void Choice_ResultOr_Associativity()
        {
            Property.Check(LawInputs.ResultIntStr, LawInputs.ResultIntStr, LawInputs.ResultIntStr, (a, b, c) =>
                Expect.Equal(a.Or(b).Or(c), a.Or(b.Or(c))))
                .AssertInputs(0xEE79F1B3A1677BADUL);
        }

        [Test]
        public void Choice_MaybeOr_AReceiverWithAValueIsKept()
        {
            Property.Check(Gens.Int, LawInputs.MaybeInt, (x, fallback) =>
                Expect.Equal(Maybe<int>.From(x).Or(fallback), Maybe<int>.From(x)))
                .AssertInputs(0x325C4B22D415F575UL);
        }

        /// <summary>None is a left identity of Maybe.Or.</summary>
        [Test]
        public void Choice_MaybeOr_NoneGivesTheFallback()
        {
            Property.Check(LawInputs.MaybeInt, fallback =>
                Expect.Equal(Maybe<int>.None.Or(fallback), fallback))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        /// <summary>None is also a right identity of Maybe.Or (Result.Or has none).</summary>
        [Test]
        public void Choice_MaybeOr_NoneIsARightIdentity()
        {
            Property.Check(LawInputs.MaybeInt, m =>
                Expect.Equal(m.Or(Maybe<int>.None), m))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        [Test]
        public void Choice_MaybeOr_Associativity()
        {
            Property.Check(LawInputs.MaybeInt, LawInputs.MaybeInt, LawInputs.MaybeInt, (a, b, c) =>
                Expect.Equal(a.Or(b).Or(c), a.Or(b.Or(c))))
                .AssertInputs(0x744D20AF8E5D6DB3UL);
        }

        /// <summary>Or(value) == Or(From(value)), so a null fallback value gives None (X4, #62).</summary>
        [Test]
        public void Choice_MaybeOrValue_IsOrOfFromTheValue()
        {
            Property.Check(LawInputs.MaybeStr, Gens.StrOrNull, (m, value) =>
                Expect.Equal(m.Or(value), m.Or(Maybe<string>.From(value))))
                .AssertInputs(0x77016BC608401F76UL);
        }

        [Test]
        public void Choice_ResultOrElse_IsOrOfTheFallbacksResult()
        {
            Property.Check(LawInputs.ResultIntStr, LawInputs.ResultIntStr, (r, fallback) =>
            {
                var calls = 0;
                var actual = r.OrElse(() =>
                {
                    calls++;
                    return fallback;
                });

                Expect.Equal(actual, r.Or(fallback));
                Expect.Equal(calls, r.IsFailure ? 1 : 0, "calls of the fallback function");
            }).AssertInputs(0x6C29649BA0A6BEABUL);
        }

        [Test]
        public void Choice_MaybeOrElse_IsOrOfTheFallbacksMaybe()
        {
            Property.Check(LawInputs.MaybeInt, LawInputs.MaybeInt, (m, fallback) =>
            {
                var calls = 0;
                var actual = m.OrElse(() =>
                {
                    calls++;
                    return fallback;
                });

                Expect.Equal(actual, m.Or(fallback));
                Expect.Equal(calls, m.HasValue ? 0 : 1, "calls of the fallback function");
            }).AssertInputs(0x8C56FE9A7B558630UL);
        }

        /// <summary>The OrElse that falls back to a Result: m.OrElse(f) == m.ToResult(e).Or(f()) for every error e.</summary>
        [Test]
        public void Choice_MaybeOrElseResult_IsToResultOrTheFallbacksResult()
        {
            Property.Check(LawInputs.MaybeInt, LawInputs.ResultIntStr, Gens.Str, (m, fallback, e) =>
            {
                var calls = 0;
                var actual = m.OrElse(() =>
                {
                    calls++;
                    return fallback;
                });

                Expect.Equal(actual, m.ToResult(e).Or(fallback));
                Expect.Equal(calls, m.HasValue ? 0 : 1, "calls of the fallback function");
            }).AssertInputs(0x37549AA1AE52C541UL);
        }
    }
}
