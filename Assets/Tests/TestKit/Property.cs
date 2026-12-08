using System;
using System.Globalization;
using NUnit.Framework;

namespace NOPE.TestKit
{
    /// <summary>
    /// Minimal property runner: draws inputs from a fixed seed and reports the first counterexample
    /// with the seed and the case index that replay it. No reflection, no code generation, no
    /// shrinking; the generators favor small and edge values instead.
    /// </summary>
    public static class Property
    {
        /// <summary>"NOPE" in ASCII.</summary>
        public const ulong DefaultSeed = 0x4E4F5045UL;

        public const int DefaultCases = 200;

        public static void ForAll<TA>(Gen<TA> genA, Action<TA> property, int cases = DefaultCases, ulong seed = DefaultSeed)
        {
            var rng = new Rng(seed);
            for (var i = 0; i < cases; i++)
            {
                var a = genA(rng);
                Run(() => property(a), seed, i, () => Describe.Value(a));
            }
        }

        public static void ForAll<TA, TB>(Gen<TA> genA, Gen<TB> genB, Action<TA, TB> property, int cases = DefaultCases, ulong seed = DefaultSeed)
        {
            var rng = new Rng(seed);
            for (var i = 0; i < cases; i++)
            {
                var a = genA(rng);
                var b = genB(rng);
                Run(() => property(a, b), seed, i, () => Describe.Value(a) + ", " + Describe.Value(b));
            }
        }

        public static void ForAll<TA, TB, TC>(
            Gen<TA> genA, Gen<TB> genB, Gen<TC> genC, Action<TA, TB, TC> property, int cases = DefaultCases, ulong seed = DefaultSeed)
        {
            var rng = new Rng(seed);
            for (var i = 0; i < cases; i++)
            {
                var a = genA(rng);
                var b = genB(rng);
                var c = genC(rng);
                Run(() => property(a, b, c), seed, i, () => Describe.Value(a) + ", " + Describe.Value(b) + ", " + Describe.Value(c));
            }
        }

        /// <summary>
        /// Runs a law: as <see cref="ForAll{TA}"/>, with the run of this process (<see cref="PropertyRun.Current"/>) unless
        /// <paramref name="run"/> is given, and reports how many cases held and a checksum of their inputs.
        /// </summary>
        public static PropertyReport Check<TA>(Gen<TA> genA, Action<TA> property, PropertyRun run = null)
        {
            run = run ?? PropertyRun.Current;
            var rng = new Rng(run.Seed);
            var checksum = PropertyReport.EmptyChecksum;
            var held = 0;
            for (var i = 0; i < run.Cases; i++)
            {
                var a = genA(rng);
                var inputs = Describe.Value(a);
                checksum = PropertyReport.AddCase(checksum, inputs);
                Run(() => property(a), run.Seed, i, () => inputs);
                held++;
            }

            return new PropertyReport(run, held, checksum);
        }

        /// <inheritdoc cref="Check{TA}"/>
        public static PropertyReport Check<TA, TB>(Gen<TA> genA, Gen<TB> genB, Action<TA, TB> property, PropertyRun run = null)
        {
            run = run ?? PropertyRun.Current;
            var rng = new Rng(run.Seed);
            var checksum = PropertyReport.EmptyChecksum;
            var held = 0;
            for (var i = 0; i < run.Cases; i++)
            {
                var a = genA(rng);
                var b = genB(rng);
                var inputs = Describe.Value(a) + ", " + Describe.Value(b);
                checksum = PropertyReport.AddCase(checksum, inputs);
                Run(() => property(a, b), run.Seed, i, () => inputs);
                held++;
            }

            return new PropertyReport(run, held, checksum);
        }

        /// <inheritdoc cref="Check{TA}"/>
        public static PropertyReport Check<TA, TB, TC>(
            Gen<TA> genA, Gen<TB> genB, Gen<TC> genC, Action<TA, TB, TC> property, PropertyRun run = null)
        {
            run = run ?? PropertyRun.Current;
            var rng = new Rng(run.Seed);
            var checksum = PropertyReport.EmptyChecksum;
            var held = 0;
            for (var i = 0; i < run.Cases; i++)
            {
                var a = genA(rng);
                var b = genB(rng);
                var c = genC(rng);
                var inputs = Describe.Value(a) + ", " + Describe.Value(b) + ", " + Describe.Value(c);
                checksum = PropertyReport.AddCase(checksum, inputs);
                Run(() => property(a, b, c), run.Seed, i, () => inputs);
                held++;
            }

            return new PropertyReport(run, held, checksum);
        }

        private static void Run(Action body, ulong seed, int index, Func<string> describeInputs)
        {
            try
            {
                body();
            }
            catch (Exception e)
            {
                throw new AssertionException(
                    "Property failed at case #" + index + " (seed 0x" + seed.ToString("X") + ") for inputs: " + describeInputs() +
                    Environment.NewLine + e.Message, e);
            }
        }
    }

    /// <summary>
    /// The seed and the number of cases of a property run. Every pull request runs the default: the fixed seed and
    /// 200 cases, so a run draws the same cases on every runtime. The nightly .NET run sets NOPE_TEST_SEED to a random
    /// seed and NOPE_TEST_CASES to 5000 (docs/testing/README.md).
    /// </summary>
    public sealed class PropertyRun
    {
        public const string SeedVariable = "NOPE_TEST_SEED";

        public const string CasesVariable = "NOPE_TEST_CASES";

        private static PropertyRun _current;

        public PropertyRun(ulong seed, int cases)
        {
            if (cases < 1) throw new ArgumentOutOfRangeException(nameof(cases), cases, "a property runs at least one case");
            Seed = seed;
            Cases = cases;
        }

        /// <summary>The fixed seed and 200 cases.</summary>
        public static PropertyRun Default { get; } = new PropertyRun(Property.DefaultSeed, Property.DefaultCases);

        /// <summary>
        /// The run of this process: NOPE_TEST_SEED and NOPE_TEST_CASES where they are set, the default otherwise. Read once.
        /// </summary>
        public static PropertyRun Current =>
            _current ?? (_current = Parse(Environment.GetEnvironmentVariable(SeedVariable), Environment.GetEnvironmentVariable(CasesVariable)));

        public ulong Seed { get; }

        public int Cases { get; }

        /// <summary>The run of every pull request: the fixed seed and 200 cases.</summary>
        public bool IsDefault => Seed == Property.DefaultSeed && Cases == Property.DefaultCases;

        /// <summary>
        /// The run that the two variables describe. The seed is hexadecimal with a 0x prefix, as a failure message prints
        /// it, or decimal; the number of cases is decimal. A variable that is null or empty keeps its default.
        /// </summary>
        public static PropertyRun Parse(string seed, string cases)
        {
            var seedValue = Property.DefaultSeed;
            var casesValue = Property.DefaultCases;
            if (!string.IsNullOrEmpty(seed))
            {
                var hex = seed.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                var parsed = hex
                    ? ulong.TryParse(seed.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out seedValue)
                    : ulong.TryParse(seed, NumberStyles.None, CultureInfo.InvariantCulture, out seedValue);
                if (!parsed) throw new ArgumentException(SeedVariable + " is not a seed: \"" + seed + "\" (expected 0x and hexadecimal digits, or decimal digits)", nameof(seed));
            }

            if (!string.IsNullOrEmpty(cases)
                && (!int.TryParse(cases, NumberStyles.None, CultureInfo.InvariantCulture, out casesValue) || casesValue < 1))
            {
                throw new ArgumentException(CasesVariable + " is not a number of cases: \"" + cases + "\" (expected a positive decimal number)", nameof(cases));
            }

            return new PropertyRun(seedValue, casesValue);
        }

        public override string ToString() => "seed 0x" + Seed.ToString("X", CultureInfo.InvariantCulture) + ", " + Cases.ToString(CultureInfo.InvariantCulture) + " cases";
    }

    /// <summary>What <see cref="Property.Check{TA}"/> ran: how many cases held, and a checksum of their inputs.</summary>
    public sealed class PropertyReport
    {
        /// <summary>The FNV-1a (64 bit) offset basis: the checksum of no case.</summary>
        public const ulong EmptyChecksum = 0xCBF29CE484222325UL;

        private const ulong Prime = 0x100000001B3UL;

        public PropertyReport(PropertyRun run, int cases, ulong checksum)
        {
            Run = run;
            Cases = cases;
            Checksum = checksum;
        }

        public PropertyRun Run { get; }

        /// <summary>The number of cases that ran and held.</summary>
        public int Cases { get; }

        /// <summary>
        /// FNV-1a (64 bit) over the UTF-16 code units of the inputs of every case, as a failure message prints them,
        /// each case followed by a line feed. The same seed gives the same checksum on every runtime.
        /// </summary>
        public ulong Checksum { get; }

        /// <summary>Adds the inputs of one case to a checksum.</summary>
        public static ulong AddCase(ulong checksum, string inputs)
        {
            unchecked
            {
                foreach (var unit in inputs)
                {
                    checksum = (checksum ^ unit) * Prime;
                }

                return (checksum ^ '\n') * Prime;
            }
        }

        /// <summary>
        /// With the default run, asserts that all 200 cases ran and that their inputs have the checksum
        /// <paramref name="expected"/>: a generator change is then a visible diff of the test, and a runtime that drew
        /// other cases fails. Another run (the nightly one) draws other inputs; it asserts the number of cases and
        /// prints the run and the checksum.
        /// </summary>
        public void AssertInputs(ulong expected)
        {
            if (Cases != Run.Cases)
            {
                throw new AssertionException(
                    "the property ran " + Cases.ToString(CultureInfo.InvariantCulture) + " of " + Run.Cases.ToString(CultureInfo.InvariantCulture) + " cases (" + Run + ")");
            }

            if (!Run.IsDefault)
            {
                TestContext.Progress.WriteLine(TestContext.CurrentContext.Test.Name + ": " + this);
                return;
            }

            if (Checksum != expected)
            {
                throw new AssertionException(
                    "the generated inputs changed: checksum " + Hex(Checksum) + ", expected " + Hex(expected) + " (" + Run + "). "
                    + "The same seed must draw the same cases on every runtime; after a deliberate generator change, update the expected checksum.");
            }
        }

        /// <summary>The run, the cases that held and the checksum, as the nightly run prints them.</summary>
        public override string ToString() =>
            Run + ", " + Cases.ToString(CultureInfo.InvariantCulture) + " held, checksum " + Hex(Checksum);

        private static string Hex(ulong value) => "0x" + value.ToString("X16", CultureInfo.InvariantCulture);
    }
}
