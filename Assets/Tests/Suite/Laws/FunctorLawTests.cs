using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Functor laws (test-architecture.md, section 6): mapping the identity changes nothing, and mapping two functions
    /// one after the other is mapping their composition. Result.MapError is the functor of the error channel.
    /// </summary>
    public sealed class FunctorLawTests
    {
        [Test]
        public void Functor_ResultMap_Identity()
        {
            // DEMO for PR #143, reverted by the next commit: with any run but the default one, this law fails on
            // Success(int.MaxValue), so that the nightly job's failure issue can be shown working.
            Property.Check(LawInputs.ResultIntStr, r =>
            {
                Expect.Equal(r.Map(x => x), r);
                if (!PropertyRun.Current.IsDefault && r.IsSuccess && r.Value == int.MaxValue)
                    Expect.Equal(r.Value, 0, "seeded demo failure (PR #143): Success(int.MaxValue)");
            }).AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        [Test]
        public void Functor_ResultMap_Composition()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntFunc, Gens.IntFunc, (r, f, g) =>
                Expect.Equal(r.Map(f.Invoke).Map(g.Invoke), r.Map(x => g.Invoke(f.Invoke(x)))))
                .AssertInputs(0xE0A87EE2AE89EB6FUL);
        }

        /// <summary>On the error channel; a success, also of null, passes through unchanged.</summary>
        [Test]
        public void Functor_ResultMapError_Identity()
        {
            Property.Check(LawInputs.ResultStrInt, r => Expect.Equal(r.MapError(e => e), r))
                .AssertInputs(0xE60AD9E54F840A81UL);
        }

        [Test]
        public void Functor_ResultMapError_Composition()
        {
            Property.Check(LawInputs.ResultStrInt, Gens.IntFunc, Gens.IntFunc, (r, f, g) =>
                Expect.Equal(r.MapError(f.Invoke).MapError(g.Invoke), r.MapError(e => g.Invoke(f.Invoke(e)))))
                .AssertInputs(0x2330E2F4E7622341UL);
        }

        [Test]
        public void Functor_MaybeMap_Identity()
        {
            Property.Check(LawInputs.MaybeInt, m => Expect.Equal(m.Map(x => x), m))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        /// <summary>For functions that do not return null; see the X4 test below for those that do.</summary>
        [Test]
        public void Functor_MaybeMap_Composition()
        {
            Property.Check(LawInputs.MaybeInt, Gens.IntFunc, Gens.IntFunc, (m, f, g) =>
                Expect.Equal(m.Map(f.Invoke).Map(g.Invoke), m.Map(x => g.Invoke(f.Invoke(x)))))
                .AssertInputs(0x0625039C0CCCBB7DUL);
        }

        [Test]
        public void Functor_MaybeSelect_Identity()
        {
            Property.Check(LawInputs.MaybeStr, m => Expect.Equal(m.Select(x => x), m))
                .AssertInputs(0x2CF6097891E3A0A0UL);
        }

        /// <summary>For functions that do not return null (Gens.StrFunc never does).</summary>
        [Test]
        public void Functor_MaybeSelect_Composition()
        {
            Property.Check(LawInputs.MaybeStr, Gens.StrFunc, Gens.StrFunc, (m, f, g) =>
                Expect.Equal(m.Select(f.Invoke).Select(g.Invoke), m.Select(x => g.Invoke(f.Invoke(x)))))
                .AssertInputs(0x19906CF305C689DCUL);
        }

        /// <summary>
        /// Declared deviation X4 (behavior-contract.md, sections 6 and 8; #62): Map and Select wrap the result of the
        /// selector with Maybe.From, so a first function that returns null ends the chain with None, while the composed
        /// function passes null on to the second function. The composition law fails for every receiver with a value.
        /// When #62 changes this, this test fails and has to change with it.
        /// </summary>
        [Test]
        public void Functor_MaybeMapAndSelect_Composition_FailsWhenTheFirstFunctionReturnsNull_X4_Issue62()
        {
            Func<string, string> toNull = _ => null;
            var failures = 0;

            Property.Check(LawInputs.MaybeStr, Gens.StrFunc, (m, g) =>
            {
                var composed = m.HasValue ? Maybe<string>.From(g.Invoke(null)) : Maybe<string>.None;

                Expect.Equal(m.Map(toNull).Map(g.Invoke), Maybe<string>.None, "Map, one after the other");
                Expect.Equal(m.Map(x => g.Invoke(toNull(x))), composed, "Map, composed");
                Expect.Equal(m.Select(toNull).Select(g.Invoke), Maybe<string>.None, "Select, one after the other");
                Expect.Equal(m.Select(x => g.Invoke(toNull(x))), composed, "Select, composed");
                if (m.HasValue) failures++;
            }).AssertInputs(0x35C761163C46E6F5UL);

            Assert.That(failures, Is.GreaterThan(0), "no receiver had a value, so the law was never shown to fail");
        }
    }
}
