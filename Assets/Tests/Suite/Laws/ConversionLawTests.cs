using System.Collections.Generic;
using System.Linq;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Conversions between Maybe, Result and plain values (test-architecture.md, section 6): each agrees with the
    /// state and the payload it reads.
    /// </summary>
    public sealed class ConversionLawTests
    {
        /// <summary>m.ToResult(e) == (m.HasValue ? Success(m.Value) : Failure(e)).</summary>
        [Test]
        public void Conversion_MaybeToResult_IsSuccessOfTheValueOrFailureOfTheError()
        {
            Property.Check(LawInputs.MaybeStr, Gens.Int, (m, e) =>
                Expect.Equal(m.ToResult(e), m.HasValue ? Result<string, int>.Success(m.Value) : Result<string, int>.Failure(e)))
                .AssertInputs(0x4F52FBCBFE0A7767UL);
        }

        [Test]
        public void Conversion_ResultTryGetValue_AgreesWithIsSuccessAndValue()
        {
            Property.Check(LawInputs.ResultStrInt, r =>
            {
                var found = r.TryGetValue(out var value);

                Expect.Equal(found, r.IsSuccess, "return value");
                Expect.Equal(value, r.IsSuccess ? r.Value : null, "out value");
            }).AssertInputs(0xE60AD9E54F840A81UL);
        }

        [Test]
        public void Conversion_ResultTryGetError_AgreesWithIsFailureAndError()
        {
            Property.Check(LawInputs.ResultStrInt, r =>
            {
                var found = r.TryGetError(out var error);

                Expect.Equal(found, r.IsFailure, "return value");
                Expect.Equal(error, r.IsFailure ? r.Error : 0, "out value");
            }).AssertInputs(0xE60AD9E54F840A81UL);
        }

        [Test]
        public void Conversion_MaybeTryGetValue_AgreesWithHasValueAndValue()
        {
            Property.Check(LawInputs.MaybeStr, m =>
            {
                var found = m.TryGetValue(out var value);

                Expect.Equal(found, m.HasValue, "return value");
                Expect.Equal(value, m.HasValue ? m.Value : null, "out value");
            }).AssertInputs(0x2CF6097891E3A0A0UL);
        }

        /// <summary>Choose() is the values of the items that have one, in order.</summary>
        [Test]
        public void Conversion_Choose_IsTheValuesOfTheItemsThatHaveOne()
        {
            Property.Check(LawInputs.MaybeArrays, items =>
                Expect.Equal(items.Choose().ToArray(), ValuesOf(items).ToArray()))
                .AssertInputs(0xE2DDE75744DCB293UL);
        }

        /// <summary>Choose(f) is f of the values of the items that have one, in order.</summary>
        [Test]
        public void Conversion_ChooseWithASelector_IsTheSelectorOfTheValues()
        {
            Property.Check(LawInputs.MaybeArrays, Gens.IntFunc, (items, f) =>
                Expect.Equal(items.Choose(f.Invoke).ToArray(), ValuesOf(items).Select(f.Invoke).ToArray()))
                .AssertInputs(0x24AD1CC5BAAA3113UL);
        }

        private static List<int> ValuesOf(Maybe<int>[] items)
        {
            var values = new List<int>();
            foreach (var item in items)
            {
                if (item.HasValue) values.Add(item.Value);
            }

            return values;
        }
    }
}
