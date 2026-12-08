using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The random source, the generators and the property runner. The expected numbers were computed
    /// with an independent implementation of SplitMix64; the first four of seed 0 are its published
    /// test vectors. A runtime that computed another sequence would make every property test
    /// irreproducible on the others.
    /// </summary>
    public sealed class PropertyTests
    {
        private static readonly Gen<int> Digit = rng => rng.Next(10);

        [Test]
        public void Rng_GivesTheSplitMix64Sequence()
        {
            var zero = new Rng(0);
            var nope = new Rng(Property.DefaultSeed);

            Assert.AreEqual(0xE220A8397B1DCDAFUL, zero.NextUInt64());
            Assert.AreEqual(0x6E789E6AA1B965F4UL, zero.NextUInt64());
            Assert.AreEqual(0x06C45D188009454FUL, zero.NextUInt64());
            Assert.AreEqual(0xF88BB8A8724C81ECUL, zero.NextUInt64());

            Assert.AreEqual(0x4E4F5045UL, Property.DefaultSeed);
            Assert.AreEqual(0x04DAF52A6A5B90B5UL, nope.NextUInt64());
            Assert.AreEqual(0xD40F83AED343920FUL, nope.NextUInt64());
            Assert.AreEqual(0x43AE9750A45D8AC5UL, nope.NextUInt64());
            Assert.AreEqual(0x0A7977354418D119UL, nope.NextUInt64());
        }

        [Test]
        public void Rng_Next_IsTheRemainder_AndNextBoolTheLowestBit()
        {
            var digits = new Rng(Property.DefaultSeed);
            var bits = new Rng(Property.DefaultSeed);
            var thousands = new Rng(7);

            foreach (var expected in new[] { 1, 1, 9, 9, 2, 9, 0, 8, 3, 7, 3, 1 })
            {
                Assert.AreEqual(expected, digits.Next(10));
            }

            foreach (var expected in new[] { true, true, true, true, false, true, false, false, true, true, true, true })
            {
                Assert.AreEqual(expected, bits.NextBool());
            }

            foreach (var expected in new[] { 487, 804, 346, 203, 674, 305 })
            {
                Assert.AreEqual(expected, thousands.Next(1000));
            }
        }

        [Test]
        public void Gens_Int_GivesSmallValuesAndEdgeCases()
        {
            var rng = new Rng(1);
            var edges = new HashSet<int> { 0, 1, -1, 2, 7, 42, int.MaxValue, int.MinValue };
            var seen = new HashSet<int>();
            for (var i = 0; i < 4000; i++)
            {
                var value = Gens.Int(rng);
                seen.Add(value);
                Assert.IsTrue(edges.Contains(value) || (value >= -1000 && value <= 1000), "out of range: " + value);
            }

            Assert.IsTrue(seen.IsSupersetOf(edges), "every edge case is drawn");
            Assert.IsTrue(seen.Contains(-1000) || seen.Contains(-999) || seen.Contains(-998), "the range starts at -1000");
            Assert.IsTrue(seen.Contains(1000) || seen.Contains(999) || seen.Contains(998), "the range ends at 1000");
            Assert.Greater(seen.Count, 1000);
        }

        [Test]
        public void Gens_Str_GivesTheSampleStrings()
        {
            var rng = new Rng(1);
            var seen = new HashSet<string>();
            for (var i = 0; i < 500; i++)
            {
                var text = Gens.Str(rng);
                Assert.IsNotNull(text);
                seen.Add(text);
            }

            CollectionAssert.AreEquivalent(new[] { "", "a", "e1", "e2", "boom", "not found", "한글" }, seen);
        }

        [Test]
        public void Gens_IntFunc_GivesFunctionsThatPrintAsWhatTheyCompute()
        {
            var rng = new Rng(1);
            var kinds = new HashSet<string>();
            for (var i = 0; i < 500; i++)
            {
                var f = Gens.IntFunc(rng);
                Assert.AreEqual(f.Name, f.ToString());
                Assert.AreNotEqual(f.Invoke(10), f.Invoke(11), f.Name + " must depend on its argument");

                const string prefix = "x => ";
                StringAssert.StartsWith(prefix, f.Name);
                var body = f.Name.Substring(prefix.Length);
                if (body.StartsWith("x + "))
                {
                    kinds.Add("+");
                    Assert.AreEqual(10 + int.Parse(body.Substring(4)), f.Invoke(10), f.Name);
                }
                else if (body.StartsWith("x * "))
                {
                    kinds.Add("*");
                    StringAssert.EndsWith(" + 1", body);
                    Assert.AreEqual(10 * int.Parse(body.Substring(4, body.Length - 8)) + 1, f.Invoke(10), f.Name);
                }
                else if (body.StartsWith("x ^ "))
                {
                    kinds.Add("^");
                    Assert.AreEqual(10 ^ int.Parse(body.Substring(4)), f.Invoke(10), f.Name);
                }
                else
                {
                    kinds.Add("-");
                    StringAssert.EndsWith(" - x", body);
                    Assert.AreEqual(int.Parse(body.Substring(0, body.Length - 4)) - 10, f.Invoke(10), f.Name);
                }
            }

            Assert.AreEqual(4, kinds.Count);
            Assert.AreEqual(int.MinValue, new NamedFunc<int, int>("overflow", x => x).Invoke(int.MinValue));
        }

        /// <summary>
        /// A failing property prints its seed; the same seed must give the same functions on every
        /// runtime, so their names are pinned for the default seed.
        /// </summary>
        [Test]
        public void Gens_IntFunc_AndIntBinder_GiveTheGoldenFunctionsForTheDefaultSeed()
        {
            var rng = new Rng(Property.DefaultSeed);
            var names = new List<string>();
            for (var i = 0; i < 12; i++)
            {
                names.Add(Gens.IntFunc(rng).Name);
            }

            for (var i = 0; i < 3; i++)
            {
                names.Add(Gens.IntBinder(rng).Name);
            }

            CollectionAssert.AreEqual(
                new[]
                {
                    "x => x ^ 4", "x => x * 4 + 1", "x => x * -4 + 1", "x => -3 - x", "x => x ^ 3", "x => x ^ 0",
                    "x => x + -1", "x => x ^ 3", "x => x + -2", "x => x * 1 + 1", "x => x + -1", "x => x ^ -4",
                    "x => x % 2 == 0 ? Failure(\"div2:\" + x) : Success((x => -3 - x)(x))",
                    "x => x % 3 == 0 ? Failure(\"div3:\" + x) : Success((x => x + 4)(x))",
                    "x => x % 3 == 0 ? Failure(\"div3:\" + x) : Success((x => x ^ -1)(x))",
                },
                names);
        }

        [Test]
        public void Gens_IntBinder_FailsForMultiplesOfItsDivisor()
        {
            var rng = new Rng(1);
            var divisors = new HashSet<int>();
            for (var i = 0; i < 200; i++)
            {
                var binder = Gens.IntBinder(rng);
                const string prefix = "x => x % ";
                StringAssert.StartsWith(prefix, binder.Name);
                var k = int.Parse(binder.Name.Substring(prefix.Length, 1));
                divisors.Add(k);
                StringAssert.Contains(" == 0 ? Failure(\"div" + k + ":\" + x) : Success((x => ", binder.Name);

                Expect.Equal(binder.Invoke(k * 3), Result<int, string>.Failure("div" + k + ":" + (k * 3)), binder.Name);
                Assert.IsTrue(binder.Invoke(k * 3 + 1).IsSuccess, binder.Name);
                Assert.AreNotEqual(binder.Invoke(k * 3 + 1).Value, binder.Invoke(k * 6 + 1).Value, binder.Name);
            }

            CollectionAssert.AreEquivalent(new[] { 2, 3, 4, 5, 6 }, divisors);
        }

        [Test]
        public void Gens_Result_AndMaybe_GiveOneFailureOrNoneInThree()
        {
            var rng = new Rng(1);
            var result = Gens.Result<int, string>(r => 5, r => "e");
            var maybe = Gens.Maybe<int>(r => 5);
            var failures = 0;
            var nones = 0;
            for (var i = 0; i < 3000; i++)
            {
                var drawn = result(rng);
                if (drawn.IsFailure) failures++;
                Expect.Equal(drawn, drawn.IsSuccess ? Result<int, string>.Success(5) : Result<int, string>.Failure("e"));

                var drawnMaybe = maybe(rng);
                if (!drawnMaybe.HasValue) nones++;
                Expect.Equal(drawnMaybe, drawnMaybe.HasValue ? Maybe<int>.From(5) : Maybe<int>.None);
            }

            Assert.That(failures, Is.InRange(900, 1100));
            Assert.That(nones, Is.InRange(900, 1100));
        }

        [Test]
        public void ForAll_RunsThePropertyOnEveryCase()
        {
            var one = 0;
            var two = 0;
            var three = 0;
            var few = 0;

            Property.ForAll(Digit, a => one++);
            Property.ForAll(Digit, Digit, (a, b) => two++);
            Property.ForAll(Digit, Digit, Digit, (a, b, c) => three++);
            Property.ForAll(Digit, a => few++, cases: 7);

            Assert.AreEqual(200, Property.DefaultCases);
            Assert.AreEqual(200, one);
            Assert.AreEqual(200, two);
            Assert.AreEqual(200, three);
            Assert.AreEqual(7, few);
        }

        [Test]
        public void ForAll_DrawsTheSameInputsForTheSameSeed()
        {
            var drawn = new List<int>();
            var pairs = new List<(int, int)>();
            var triples = new List<(int, int, int)>();

            Property.ForAll(Digit, a => drawn.Add(a), cases: 10);
            Property.ForAll(Digit, Digit, (a, b) => pairs.Add((a, b)), cases: 4);
            Property.ForAll(Digit, Digit, Digit, (a, b, c) => triples.Add((a, b, c)), cases: 4);

            CollectionAssert.AreEqual(new[] { 1, 1, 9, 9, 2, 9, 0, 8, 3, 7 }, drawn);
            CollectionAssert.AreEqual(new[] { (1, 1), (9, 9), (2, 9), (0, 8) }, pairs);
            CollectionAssert.AreEqual(new[] { (1, 1, 9), (9, 2, 9), (0, 8, 3), (7, 3, 1) }, triples);
        }

        [Test]
        public void ForAll_ReportsSeedCaseAndInputsOfTheFirstCounterexample()
        {
            var inner = new InvalidOperationException("seven is not allowed");

            var e = Assert.Throws<AssertionException>(() => Property.ForAll(Digit, a =>
            {
                if (a == 7) throw inner;
            }));

            Assert.AreEqual("Property failed at case #9 (seed 0x4E4F5045) for inputs: 7" + Environment.NewLine + "seven is not allowed", e.Message);
            Assert.AreSame(inner, e.InnerException);
        }

        [Test]
        public void ForAll_ReportsEveryInput_AndAGivenSeed()
        {
            Gen<string> text = rng => "t" + rng.Next(10);

            var two = Assert.Throws<AssertionException>(() => Property.ForAll(Digit, text, (a, b) => Expect.Equal(b, "t1", "second")));
            var three = Assert.Throws<AssertionException>(() => Property.ForAll(Digit, Digit, text, (a, b, c) => Expect.NotEqual(a, 7)));
            var seeded = Assert.Throws<AssertionException>(() => Property.ForAll(Digit, a => Expect.NotEqual(a, 6), seed: 0xABCDEF));

            Assert.AreEqual(
                "Property failed at case #1 (seed 0x4E4F5045) for inputs: 9, \"t9\"" + Environment.NewLine + "second: expected \"t1\" but was \"t9\"",
                two.Message);
            Assert.AreEqual(
                "Property failed at case #3 (seed 0x4E4F5045) for inputs: 7, 3, \"t1\"" + Environment.NewLine + "did not expect 7",
                three.Message);
            Assert.AreEqual("Property failed at case #3 (seed 0xABCDEF) for inputs: 6" + Environment.NewLine + "did not expect 6", seeded.Message);
        }
    }
}
