using System;
using System.Collections.Generic;
using System.Globalization;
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

        // ---- Generators and function pools added by #71 ------------------------------------------

        [Test]
        public void Gens_StrOrNull_GivesTheSampleStringsAndNull_NullInOneDrawOfEight()
        {
            var rng = new Rng(1);
            var seen = new HashSet<string>();
            var nulls = 0;
            for (var i = 0; i < 4000; i++)
            {
                var text = Gens.StrOrNull(rng);
                if (text == null) nulls++;
                else seen.Add(text);
            }

            CollectionAssert.AreEquivalent(new[] { "", "a", "e1", "e2", "boom", "not found", "한글" }, seen);
            Assert.That(nulls, Is.InRange(400, 600));
        }

        [Test]
        public void Gens_StrFunc_GivesFunctionsThatPrintAsWhatTheyCompute_AndNeverReturnNull()
        {
            var rng = new Rng(1);
            var kinds = new HashSet<string>();
            var tags = new HashSet<string>();
            for (var i = 0; i < 300; i++)
            {
                var f = Gens.StrFunc(rng);
                Assert.AreEqual(f.Name, f.ToString());
                Assert.AreNotEqual(f.Invoke("a"), f.Invoke("b"), f.Name + " must depend on its argument");
                Assert.IsNotNull(f.Invoke(null), f.Name + " must not return null");

                var name = f.Name;
                var tag = name.Substring(name.IndexOf('"') + 1, 1);
                tags.Add(tag);
                if (name == "s => s + \"" + tag + "\"")
                {
                    kinds.Add("suffix");
                    Assert.AreEqual("ab" + tag, f.Invoke("ab"), name);
                }
                else if (name == "s => \"" + tag + "\" + s")
                {
                    kinds.Add("prefix");
                    Assert.AreEqual(tag + "ab", f.Invoke("ab"), name);
                }
                else
                {
                    Assert.AreEqual("s => s + s + \"" + tag + "\"", name);
                    kinds.Add("twice");
                    Assert.AreEqual("abab" + tag, f.Invoke("ab"), name);
                }
            }

            Assert.AreEqual(3, kinds.Count);
            CollectionAssert.AreEquivalent(new[] { "!", "#", "x" }, tags);
        }

        [Test]
        public void Gens_IntMaybeBinder_IsNoneForMultiplesOfItsDivisor()
        {
            var rng = new Rng(1);
            var divisors = new HashSet<int>();
            for (var i = 0; i < 200; i++)
            {
                var binder = Gens.IntMaybeBinder(rng);
                const string prefix = "x => x % ";
                StringAssert.StartsWith(prefix, binder.Name);
                var k = int.Parse(binder.Name.Substring(prefix.Length, 1), CultureInfo.InvariantCulture);
                divisors.Add(k);
                StringAssert.Contains(" == 0 ? None : From((x => ", binder.Name);
                Assert.AreEqual(binder.Name, binder.ToString());

                Expect.Equal(binder.Invoke(k * 3), Maybe<int>.None, binder.Name);
                Assert.IsTrue(binder.Invoke(k * 3 + 1).HasValue, binder.Name);
                Assert.AreNotEqual(binder.Invoke(k * 3 + 1).Value, binder.Invoke(k * 6 + 1).Value, binder.Name);
            }

            CollectionAssert.AreEquivalent(new[] { 2, 3, 4, 5, 6 }, divisors);
        }

        [Test]
        public void Gens_IntFunc2_DependsOnBothArguments_AndPrintsAsWhatItComputes()
        {
            var rng = new Rng(1);
            var kinds = new HashSet<string>();
            var factors = new HashSet<int>();
            for (var i = 0; i < 300; i++)
            {
                var f = Gens.IntFunc2(rng);
                Assert.AreEqual(f.Name, f.ToString());
                Assert.AreNotEqual(f.Invoke(10, 7), f.Invoke(11, 7), f.Name + " must depend on its first argument");
                Assert.AreNotEqual(f.Invoke(10, 7), f.Invoke(10, 8), f.Name + " must depend on its second argument");

                const string prefix = "(x, y) => ";
                StringAssert.StartsWith(prefix, f.Name);
                var body = f.Name.Substring(prefix.Length);
                if (body.StartsWith("x * ", StringComparison.Ordinal))
                {
                    kinds.Add("*");
                    StringAssert.EndsWith(" + y", body);
                    var factor = int.Parse(body.Substring(4, body.Length - 8), CultureInfo.InvariantCulture);
                    Assert.AreNotEqual(0, factor, f.Name);
                    factors.Add(factor);
                    Assert.AreEqual(10 * factor + 7, f.Invoke(10, 7), f.Name);
                }
                else if (body.StartsWith("x - y + ", StringComparison.Ordinal))
                {
                    kinds.Add("-");
                    Assert.AreEqual(10 - 7 + int.Parse(body.Substring(8), CultureInfo.InvariantCulture), f.Invoke(10, 7), f.Name);
                }
                else
                {
                    kinds.Add("^");
                    StringAssert.StartsWith("x ^ (y + ", body);
                    var k = int.Parse(body.Substring(9, body.Length - 10), CultureInfo.InvariantCulture);
                    Assert.AreEqual(10 ^ (7 + k), f.Invoke(10, 7), f.Name);
                }
            }

            Assert.AreEqual(3, kinds.Count);
            CollectionAssert.AreEquivalent(new[] { -4, -3, -2, -1, 1, 2, 3, 4, 5 }, factors, "factors: k from -4 to 4, with 5 for k = 0");
            Assert.AreEqual(int.MinValue, new NamedFunc<int, int, int>("overflow", (x, y) => unchecked(x + y)).Invoke(int.MaxValue, 1));
        }

        [Test]
        public void Gens_IntPredicate_PrintsAsWhatItComputes_AndDependsOnItsArgument()
        {
            var rng = new Rng(1);
            var kinds = new HashSet<string>();
            for (var i = 0; i < 300; i++)
            {
                var p = Gens.IntPredicate(rng);
                Assert.AreEqual(p.Name, p.ToString());

                const string prefix = "x => x ";
                StringAssert.StartsWith(prefix, p.Name);
                var body = p.Name.Substring(prefix.Length);
                Func<int, bool> expected;
                if (body.StartsWith("% ", StringComparison.Ordinal))
                {
                    kinds.Add("%");
                    StringAssert.EndsWith(" == 0", body);
                    var divisor = int.Parse(body.Substring(2, body.Length - 7), CultureInfo.InvariantCulture);
                    Assert.That(divisor, Is.InRange(2, 6), p.Name);
                    expected = x => x % divisor == 0;
                }
                else if (body.StartsWith("> ", StringComparison.Ordinal))
                {
                    kinds.Add(">");
                    var k = int.Parse(body.Substring(2), CultureInfo.InvariantCulture);
                    expected = x => x > k;
                }
                else
                {
                    kinds.Add("<");
                    StringAssert.StartsWith("< ", body);
                    var k = int.Parse(body.Substring(2), CultureInfo.InvariantCulture);
                    expected = x => x < k;
                }

                var outcomes = new HashSet<bool>();
                for (var x = -8; x <= 8; x++)
                {
                    Assert.AreEqual(expected(x), p.Invoke(x), p.Name + " at " + x);
                    outcomes.Add(p.Invoke(x));
                }

                Assert.AreEqual(2, outcomes.Count, p.Name + " must depend on its argument");
            }

            Assert.AreEqual(3, kinds.Count);
        }

        [Test]
        public void Gens_OneOf_GivesEveryItemAndNothingElse()
        {
            var rng = new Rng(1);
            var gen = Gens.OneOf<string>(null, "", "a");
            var seen = new List<string>();
            for (var i = 0; i < 300; i++)
            {
                var item = gen(rng);
                if (!seen.Contains(item)) seen.Add(item);
            }

            CollectionAssert.AreEquivalent(new[] { null, "", "a" }, seen);
            Assert.AreEqual("items", Assert.Throws<ArgumentException>(() => Gens.OneOf<int>()).ParamName);
            Assert.AreEqual("items", Assert.Throws<ArgumentException>(() => Gens.OneOf<int>(null)).ParamName);
        }

        [Test]
        public void Gens_ArrayOf_GivesZeroToEightItemsOfTheGenerator()
        {
            var rng = new Rng(1);
            var counter = 0;
            Gen<int> next = r => ++counter;
            var lengths = new HashSet<int>();
            var expected = 0;
            for (var i = 0; i < 300; i++)
            {
                var items = Gens.ArrayOf(next)(rng);
                lengths.Add(items.Length);
                foreach (var item in items)
                {
                    Assert.AreEqual(++expected, item, "one draw per item, in order");
                }
            }

            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, lengths);
        }

        /// <summary>The functions of the new pools for the default seed, pinned as the older pools are above.</summary>
        [Test]
        public void Gens_NewPools_GiveTheGoldenFunctionsForTheDefaultSeed()
        {
            var rng = new Rng(Property.DefaultSeed);
            var names = new List<string>();
            for (var i = 0; i < 3; i++)
            {
                names.Add(Gens.StrFunc(rng).Name);
                names.Add(Gens.IntMaybeBinder(rng).Name);
                names.Add(Gens.IntFunc2(rng).Name);
                names.Add(Gens.IntPredicate(rng).Name);
            }

            CollectionAssert.AreEqual(
                new[]
                {
                    "s => s + s + \"x\"", "x => x % 6 == 0 ? None : From((x => x + 4)(x))", "(x, y) => x - y + 0", "x => x < 3",
                    "s => s + \"#\"", "x => x % 2 == 0 ? None : From((x => x + 3)(x))", "(x, y) => x ^ (y + -4)", "x => x < -1",
                    "s => s + \"!\"", "x => x % 3 == 0 ? None : From((x => x ^ -3)(x))", "(x, y) => x ^ (y + -3)", "x => x > 3",
                },
                names);
        }

        // ---- Property.Check, PropertyRun, PropertyReport ------------------------------------------

        [Test]
        public void Check_DrawsTheCasesOfForAll_AndReportsEveryCaseItRan()
        {
            var run = new PropertyRun(Property.DefaultSeed, 10);
            var one = new List<int>();
            var pairs = new List<(int, int)>();
            var triples = new List<(int, int, int)>();

            var reportOne = Property.Check(Digit, a => one.Add(a), run);
            var reportTwo = Property.Check(Digit, Digit, (a, b) => pairs.Add((a, b)), new PropertyRun(Property.DefaultSeed, 4));
            var reportThree = Property.Check(Digit, Digit, Digit, (a, b, c) => triples.Add((a, b, c)), new PropertyRun(Property.DefaultSeed, 4));

            CollectionAssert.AreEqual(new[] { 1, 1, 9, 9, 2, 9, 0, 8, 3, 7 }, one);
            CollectionAssert.AreEqual(new[] { (1, 1), (9, 9), (2, 9), (0, 8) }, pairs);
            CollectionAssert.AreEqual(new[] { (1, 1, 9), (9, 2, 9), (0, 8, 3), (7, 3, 1) }, triples);
            Assert.AreEqual(10, reportOne.Cases);
            Assert.AreEqual(4, reportTwo.Cases);
            Assert.AreEqual(4, reportThree.Cases);
            Assert.AreSame(run, reportOne.Run);
        }

        [Test]
        public void Check_WithoutARun_UsesTheRunOfThisProcess()
        {
            var cases = 0;

            var report = Property.Check(Digit, a => cases++);

            Assert.AreSame(PropertyRun.Current, report.Run);
            Assert.AreEqual(PropertyRun.Current.Cases, cases);
            Assert.AreEqual(PropertyRun.Current.Cases, report.Cases);
            Assert.AreEqual(PropertyRun.Current.Cases, Property.Check(Digit, Digit, (a, b) => { }).Cases);
            Assert.AreEqual(PropertyRun.Current.Cases, Property.Check(Digit, Digit, Digit, (a, b, c) => { }).Cases);
        }

        /// <summary>The checksum is FNV-1a (64 bit) over the inputs as a failure message prints them, one line per case.</summary>
        [Test]
        public void Check_ChecksumIsFnv1aOfTheInputsAsTheyPrint_OneLinePerCase()
        {
            Gen<string> text = rng => "t" + rng.Next(10).ToString(CultureInfo.InvariantCulture);
            var run = new PropertyRun(Property.DefaultSeed, 2);

            Assert.AreEqual(0xCBF29CE484222325UL, PropertyReport.EmptyChecksum);
            Assert.AreEqual(0xAF63C74C8601C8DDUL, PropertyReport.AddCase(PropertyReport.EmptyChecksum, ""));
            Assert.AreEqual(0x089BDC07B544E7B2UL, PropertyReport.AddCase(PropertyReport.EmptyChecksum, "a"));
            Assert.AreEqual(0xCB8E7A3AE046AEC9UL, PropertyReport.AddCase(PropertyReport.EmptyChecksum, "\"한글\""));

            var two = Property.Check(Digit, text, (a, b) => { }, run);
            Assert.AreEqual(0x39439AD536B31A95UL, two.Checksum, "the cases \"1, \\\"t1\\\"\" and \"9, \\\"t9\\\"\"");
            Assert.AreEqual(
                PropertyReport.AddCase(PropertyReport.AddCase(PropertyReport.EmptyChecksum, "1, \"t1\""), "9, \"t9\""), two.Checksum);

            var one = Property.Check(Digit, a => { }, run);
            Assert.AreEqual(PropertyReport.AddCase(PropertyReport.AddCase(PropertyReport.EmptyChecksum, "1"), "1"), one.Checksum);

            var three = Property.Check(Digit, Digit, text, (a, b, c) => { }, run);
            Assert.AreEqual(
                PropertyReport.AddCase(PropertyReport.AddCase(PropertyReport.EmptyChecksum, "1, 1, \"t9\""), "9, 2, \"t9\""), three.Checksum);
        }

        [Test]
        public void Check_ReportsSeedCaseAndInputsOfTheFirstCounterexample_LikeForAll()
        {
            var inner = new InvalidOperationException("seven is not allowed");
            Gen<string> text = rng => "t" + rng.Next(10).ToString(CultureInfo.InvariantCulture);

            var one = Assert.Throws<AssertionException>(() => Property.Check(Digit, a =>
            {
                if (a == 7) throw inner;
            }, PropertyRun.Default));
            var two = Assert.Throws<AssertionException>(() => Property.Check(Digit, text, (a, b) => Expect.Equal(b, "t1", "second"), PropertyRun.Default));
            var three = Assert.Throws<AssertionException>(() => Property.Check(Digit, Digit, text, (a, b, c) => Expect.NotEqual(a, 7), new PropertyRun(0xABCDEF, 50)));

            Assert.AreEqual("Property failed at case #9 (seed 0x4E4F5045) for inputs: 7" + Environment.NewLine + "seven is not allowed", one.Message);
            Assert.AreSame(inner, one.InnerException);
            Assert.AreEqual(
                "Property failed at case #1 (seed 0x4E4F5045) for inputs: 9, \"t9\"" + Environment.NewLine + "second: expected \"t1\" but was \"t9\"",
                two.Message);
            StringAssert.StartsWith("Property failed at case #", three.Message);
            StringAssert.Contains("(seed 0xABCDEF) for inputs: 7, ", three.Message);
        }

        [Test]
        public void PropertyRun_Default_IsTheFixedSeedAnd200Cases()
        {
            Assert.AreEqual(Property.DefaultSeed, PropertyRun.Default.Seed);
            Assert.AreEqual(200, PropertyRun.Default.Cases);
            Assert.IsTrue(PropertyRun.Default.IsDefault);
            Assert.IsTrue(new PropertyRun(0x4E4F5045, 200).IsDefault);
            Assert.IsFalse(new PropertyRun(0x4E4F5046, 200).IsDefault);
            Assert.IsFalse(new PropertyRun(0x4E4F5045, 201).IsDefault);
            Assert.AreEqual("seed 0x4E4F5045, 200 cases", PropertyRun.Default.ToString());
            Assert.AreEqual("NOPE_TEST_SEED", PropertyRun.SeedVariable);
            Assert.AreEqual("NOPE_TEST_CASES", PropertyRun.CasesVariable);
            var none = Assert.Throws<ArgumentOutOfRangeException>(() => new PropertyRun(1, 0));
            Assert.AreEqual("cases", none.ParamName);
            StringAssert.StartsWith("a property runs at least one case", none.Message);
            Assert.AreEqual(1, new PropertyRun(1, 1).Cases);
        }

        [Test]
        public void PropertyRun_Parse_ReadsAHexOrDecimalSeedAndACaseCount_AndKeepsTheDefaultForAnEmptyVariable()
        {
            var hex = PropertyRun.Parse("0x1A2b", "5000");
            var upper = PropertyRun.Parse("0X10", null);
            var decimalSeed = PropertyRun.Parse("12345", "");
            var neither = PropertyRun.Parse(null, null);
            var empty = PropertyRun.Parse("", "");
            var largest = PropertyRun.Parse("0xFFFFFFFFFFFFFFFF", "1");

            Assert.AreEqual(0x1A2BUL, hex.Seed);
            Assert.AreEqual(5000, hex.Cases);
            Assert.AreEqual(0x10UL, upper.Seed);
            Assert.AreEqual(200, upper.Cases);
            Assert.AreEqual(12345UL, decimalSeed.Seed);
            Assert.AreEqual(200, decimalSeed.Cases);
            Assert.IsTrue(neither.IsDefault);
            Assert.IsTrue(empty.IsDefault);
            Assert.AreEqual(ulong.MaxValue, largest.Seed);
            Assert.AreEqual(1, largest.Cases);
        }

        [Test]
        public void PropertyRun_Parse_RejectsWhatIsNotASeedOrACaseCount()
        {
            foreach (var seed in new[] { "0x", "0xG1", "-1", " 1", "1.5", "seed", "0x10000000000000000" })
            {
                var e = Assert.Throws<ArgumentException>(() => PropertyRun.Parse(seed, null), seed);
                StringAssert.StartsWith("NOPE_TEST_SEED is not a seed: \"" + seed + "\"", e.Message);
            }

            foreach (var cases in new[] { "0", "-5", "1e3", "x", " 5" })
            {
                var e = Assert.Throws<ArgumentException>(() => PropertyRun.Parse(null, cases), cases);
                StringAssert.StartsWith("NOPE_TEST_CASES is not a number of cases: \"" + cases + "\"", e.Message);
            }
        }

        [Test]
        public void PropertyRun_Current_IsTheRunTheEnvironmentDescribes_ReadOnce()
        {
            var expected = PropertyRun.Parse(
                Environment.GetEnvironmentVariable(PropertyRun.SeedVariable), Environment.GetEnvironmentVariable(PropertyRun.CasesVariable));

            Assert.AreEqual(expected.Seed, PropertyRun.Current.Seed);
            Assert.AreEqual(expected.Cases, PropertyRun.Current.Cases);
            Assert.AreSame(PropertyRun.Current, PropertyRun.Current);
        }

        [Test]
        public void PropertyReport_AssertInputs_WithTheDefaultRun_ChecksTheCaseCountAndTheChecksum()
        {
            new PropertyReport(PropertyRun.Default, 200, 0x1234UL).AssertInputs(0x1234UL);

            var checksum = Assert.Throws<AssertionException>(() => new PropertyReport(PropertyRun.Default, 200, 0x1234UL).AssertInputs(0xABCDUL));
            var count = Assert.Throws<AssertionException>(() => new PropertyReport(PropertyRun.Default, 199, 0x1234UL).AssertInputs(0x1234UL));

            Assert.AreEqual(
                "the generated inputs changed: checksum 0x0000000000001234, expected 0x000000000000ABCD (seed 0x4E4F5045, 200 cases). "
                + "The same seed must draw the same cases on every runtime; after a deliberate generator change, update the expected checksum.",
                checksum.Message);
            Assert.AreEqual("the property ran 199 of 200 cases (seed 0x4E4F5045, 200 cases)", count.Message);
        }

        /// <summary>The nightly run draws other inputs: their checksum is printed, not compared; the case count still is.</summary>
        [Test]
        public void PropertyReport_AssertInputs_WithAnotherRun_ChecksOnlyTheCaseCount()
        {
            var nightly = new PropertyRun(0xABCDEF, 5000);

            new PropertyReport(nightly, 5000, 0x1234UL).AssertInputs(0xABCDUL);
            var count = Assert.Throws<AssertionException>(() => new PropertyReport(nightly, 4999, 0x1234UL).AssertInputs(0x1234UL));

            Assert.AreEqual("the property ran 4999 of 5000 cases (seed 0xABCDEF, 5000 cases)", count.Message);
            Assert.AreEqual(0x1234UL, new PropertyReport(nightly, 5000, 0x1234UL).Checksum);
            Assert.AreSame(nightly, new PropertyReport(nightly, 5000, 0x1234UL).Run);
            Assert.AreEqual("seed 0xABCDEF, 5000 cases, 5000 held, checksum 0x0000000000001234", new PropertyReport(nightly, 5000, 0x1234UL).ToString());
        }
    }
}
