using System;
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
}
