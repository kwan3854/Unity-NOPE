using System.Collections.Generic;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Equality and hashing of Result and Maybe (behavior-contract.md, section 2; test-architecture.md, section 6).
    /// The pairs and triples come from small domains, so equal values are frequent; each law also asserts that its
    /// inputs had the case it is about (an equal pair, a chain of two equal pairs).
    /// </summary>
    public sealed class EqualityLawTests
    {
        // ---- Result ------------------------------------------------------------------------------

        [Test]
        public void Equality_Result_IsReflexive()
        {
            Property.Check(LawInputs.ResultStrInt, r => Assert.That(r.Equals(r), Is.True, "r.Equals(r)"))
                .AssertInputs(0xE60AD9E54F840A81UL);
        }

        [Test]
        public void Equality_Result_IsSymmetric()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, (a, b) =>
            {
                var equal = a.Equals(b);
                Expect.Equal(b.Equals(a), equal, "b.Equals(a) == a.Equals(b)");
                if (equal) equalPairs++;
            }).AssertInputs(0xCE36C5FA0D81030CUL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        [Test]
        public void Equality_Result_IsTransitive()
        {
            var chains = 0;
            Property.Check(LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, (a, b, c) =>
            {
                if (!a.Equals(b) || !b.Equals(c)) return;
                chains++;
                Assert.That(a.Equals(c), Is.True, "a.Equals(b) and b.Equals(c), so a.Equals(c)");
            }).AssertInputs(0x7B918E0C4AB94E26UL);

            Assert.That(chains, Is.GreaterThan(0), "no chain a == b == c was drawn");
        }

        /// <summary>==, !=, Equals(Result) and Equals(object) give the same answer.</summary>
        [Test]
        public void Equality_Result_OperatorsAndEqualsOverloadsAgree()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, (a, b) =>
            {
                var equal = a.Equals(b);
                Expect.Equal(a == b, equal, "a == b");
                Expect.Equal(a != b, !equal, "a != b");
                Expect.Equal(a.Equals((object)b), equal, "a.Equals((object)b)");
                if (equal) equalPairs++;
            }).AssertInputs(0xCE36C5FA0D81030CUL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        /// <summary>
        /// Equal exactly when in the same state with payloads equal by EqualityComparer.Default; with one payload type,
        /// a success is never equal to a failure with an equal payload.
        /// </summary>
        [Test]
        public void Equality_Result_IsEqualExactlyWhenStateAndPayloadAreEqual()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, (a, b) =>
            {
                var expected = a.IsSuccess == b.IsSuccess
                    && (a.IsSuccess
                        ? EqualityComparer<string>.Default.Equals(a.Value, b.Value)
                        : EqualityComparer<int>.Default.Equals(a.Error, b.Error));
                Expect.Equal(a.Equals(b), expected, "a.Equals(b)");
                if (expected) equalPairs++;
            }).AssertInputs(0xCE36C5FA0D81030CUL);

            var equalPayloadsInOtherStates = 0;
            Property.Check(LawInputs.FewResultIntInt, LawInputs.FewResultIntInt, (a, b) =>
            {
                var aPayload = a.IsSuccess ? a.Value : a.Error;
                var bPayload = b.IsSuccess ? b.Value : b.Error;
                Expect.Equal(a.Equals(b), a.IsSuccess == b.IsSuccess && aPayload == bPayload, "a.Equals(b)");
                if (a.IsSuccess != b.IsSuccess && aPayload == bPayload) equalPayloadsInOtherStates++;
            }).AssertInputs(0xC96B5341746A4582UL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
            Assert.That(equalPayloadsInOtherStates, Is.GreaterThan(0), "no success and failure with equal payloads were drawn");
        }

        [Test]
        public void Hashing_Result_EqualValuesHaveEqualHashCodes()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewResultStrInt, LawInputs.FewResultStrInt, (a, b) =>
            {
                if (!a.Equals(b)) return;
                equalPairs++;
                Expect.Equal(a.GetHashCode(), b.GetHashCode(), "hash codes of equal values");
            }).AssertInputs(0xCE36C5FA0D81030CUL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        /// <summary>
        /// The hash code is the hash code of the payload of the current state, 0 for null, so Success(x) and Failure(x)
        /// collide. This pins the contract of 1.x (behavior-contract.md, section 2), which #62 may change.
        /// </summary>
        [Test]
        public void Hashing_Result_IsThePayloadsHashCode_Issue62()
        {
            Property.Check(LawInputs.ResultStrInt, r =>
            {
                var payload = r.IsSuccess ? (r.Value == null ? 0 : r.Value.GetHashCode()) : r.Error.GetHashCode();
                Expect.Equal(r.GetHashCode(), payload, "hash code");
            }).AssertInputs(0xE60AD9E54F840A81UL);
        }

        // ---- Maybe -------------------------------------------------------------------------------

        [Test]
        public void Equality_Maybe_IsReflexive()
        {
            Property.Check(LawInputs.MaybeInt, m => Assert.That(m.Equals(m), Is.True, "m.Equals(m)"))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        [Test]
        public void Equality_Maybe_IsSymmetric()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, (a, b) =>
            {
                var equal = a.Equals(b);
                Expect.Equal(b.Equals(a), equal, "b.Equals(a) == a.Equals(b)");
                if (equal) equalPairs++;
            }).AssertInputs(0x6B28D2EF1C1F68E2UL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        [Test]
        public void Equality_Maybe_IsTransitive()
        {
            var chains = 0;
            Property.Check(LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, (a, b, c) =>
            {
                if (!a.Equals(b) || !b.Equals(c)) return;
                chains++;
                Assert.That(a.Equals(c), Is.True, "a.Equals(b) and b.Equals(c), so a.Equals(c)");
            }).AssertInputs(0xFC39CC5A47630C3CUL);

            Assert.That(chains, Is.GreaterThan(0), "no chain a == b == c was drawn");
        }

        /// <summary>==, !=, Equals(Maybe) and Equals(object) give the same answer.</summary>
        [Test]
        public void Equality_Maybe_OperatorsAndEqualsOverloadsAgree()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, (a, b) =>
            {
                var equal = a.Equals(b);
                Expect.Equal(a == b, equal, "a == b");
                Expect.Equal(a != b, !equal, "a != b");
                Expect.Equal(a.Equals((object)b), equal, "a.Equals((object)b)");
                if (equal) equalPairs++;
            }).AssertInputs(0x6B28D2EF1C1F68E2UL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        /// <summary>Two None are equal; a value equals a value by EqualityComparer.Default; a value never equals None.</summary>
        [Test]
        public void Equality_Maybe_IsEqualExactlyWhenStateAndPayloadAreEqual()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, (a, b) =>
            {
                var expected = a.HasValue == b.HasValue
                    && (!a.HasValue || EqualityComparer<int>.Default.Equals(a.Value, b.Value));
                Expect.Equal(a.Equals(b), expected, "a.Equals(b)");
                if (expected) equalPairs++;
            }).AssertInputs(0x6B28D2EF1C1F68E2UL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        [Test]
        public void Hashing_Maybe_EqualValuesHaveEqualHashCodes()
        {
            var equalPairs = 0;
            Property.Check(LawInputs.FewMaybeInt, LawInputs.FewMaybeInt, (a, b) =>
            {
                if (!a.Equals(b)) return;
                equalPairs++;
                Expect.Equal(a.GetHashCode(), b.GetHashCode(), "hash codes of equal values");
            }).AssertInputs(0x6B28D2EF1C1F68E2UL);

            Assert.That(equalPairs, Is.GreaterThan(0), "no equal pair was drawn");
        }

        /// <summary>
        /// The hash code is the hash code of the value, 0 for None (so From(0) and None collide, as ContractProbeTests
        /// pins). This pins the contract of 1.x (behavior-contract.md, section 2), which #62 may change.
        /// </summary>
        [Test]
        public void Hashing_Maybe_IsTheValuesHashCode_Issue62()
        {
            Property.Check(LawInputs.MaybeStr, m =>
                Expect.Equal(m.GetHashCode(), m.HasValue ? m.Value.GetHashCode() : 0, "hash code"))
                .AssertInputs(0x2CF6097891E3A0A0UL);
        }
    }
}
