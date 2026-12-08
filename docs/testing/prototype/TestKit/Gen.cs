using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.TestKit
{
    /// <summary>
    /// Deterministic pseudo-random source (SplitMix64). It has no dependency on System.Random, so a
    /// seed produces the same sequence on Mono, IL2CPP and CoreCLR.
    /// </summary>
    public sealed class Rng
    {
        private ulong _state;

        public Rng(ulong seed)
        {
            _state = seed;
        }

        public ulong NextUInt64()
        {
            unchecked
            {
                var z = _state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform in [0, exclusiveMax).</summary>
        public int Next(int exclusiveMax)
        {
            return (int)(NextUInt64() % (ulong)exclusiveMax);
        }

        public bool NextBool() => (NextUInt64() & 1UL) == 1UL;
    }

    /// <summary>A generator is a function of the random source. A named function, for readable counterexamples.</summary>
    public delegate T Gen<out T>(Rng rng);

    public sealed class NamedFunc<TIn, TOut>
    {
        public readonly string Name;
        public readonly Func<TIn, TOut> Invoke;

        public NamedFunc(string name, Func<TIn, TOut> invoke)
        {
            Name = name;
            Invoke = invoke;
        }

        public override string ToString() => Name;
    }

    public static class Gens
    {
        private static readonly int[] EdgeInts = { 0, 1, -1, 2, 7, 42, int.MaxValue, int.MinValue };
        private static readonly string[] Strings = { "", "a", "e1", "e2", "boom", "not found", "한글" };

        /// <summary>Small values and edge cases; half of the draws are edge cases.</summary>
        public static readonly Gen<int> Int = rng => rng.NextBool()
            ? EdgeInts[rng.Next(EdgeInts.Length)]
            : rng.Next(2001) - 1000;

        /// <summary>Never null: null has its own explicit tests.</summary>
        public static readonly Gen<string> Str = rng => Strings[rng.Next(Strings.Length)];

        public static Gen<Result<T, E>> Result<T, E>(Gen<T> value, Gen<E> error)
        {
            return rng => rng.Next(3) == 0
                ? NOPE.Runtime.Core.Result.Result<T, E>.Failure(error(rng))
                : NOPE.Runtime.Core.Result.Result<T, E>.Success(value(rng));
        }

        public static Gen<Maybe<T>> Maybe<T>(Gen<T> value)
        {
            return rng => rng.Next(3) == 0 ? NOPE.Runtime.Core.Maybe.Maybe<T>.None : NOPE.Runtime.Core.Maybe.Maybe<T>.From(value(rng));
        }

        /// <summary>int -> int functions that all depend on their argument (so a wrong argument is visible).</summary>
        public static readonly Gen<NamedFunc<int, int>> IntFunc = rng =>
        {
            var k = rng.Next(9) - 4;
            switch (rng.Next(4))
            {
                case 0: return new NamedFunc<int, int>("x => x + " + k, x => unchecked(x + k));
                case 1: return new NamedFunc<int, int>("x => x * " + k + " + 1", x => unchecked(x * k + 1));
                case 2: return new NamedFunc<int, int>("x => " + k + " - x", x => unchecked(k - x));
                default: return new NamedFunc<int, int>("x => x ^ " + k, x => x ^ k);
            }
        };

        /// <summary>int -> Result functions: success or failure depending on the argument.</summary>
        public static readonly Gen<NamedFunc<int, Result<int, string>>> IntBinder = rng =>
        {
            var k = rng.Next(5) + 2;
            var f = IntFunc(rng);
            return new NamedFunc<int, Result<int, string>>(
                "x => x % " + k + " == 0 ? Failure(\"div" + k + ":\" + x) : Success((" + f.Name + ")(x))",
                x => x % k == 0
                    ? NOPE.Runtime.Core.Result.Result<int, string>.Failure("div" + k + ":" + x)
                    : NOPE.Runtime.Core.Result.Result<int, string>.Success(f.Invoke(x)));
        };
    }

    /// <summary>
    /// Minimal property runner: draws <c>cases</c> inputs from a fixed seed and reports the first
    /// counterexample with the seed and case index needed to replay it. No reflection, no code
    /// generation: runs under IL2CPP.
    /// </summary>
    public static class Property
    {
        public const ulong DefaultSeed = 0x4E4F5045UL; // "NOPE"
        public const int DefaultCases = 200;

        public static void ForAll<A>(Gen<A> genA, Action<A> property, int cases = DefaultCases, ulong seed = DefaultSeed)
        {
            var rng = new Rng(seed);
            for (var i = 0; i < cases; i++)
            {
                var a = genA(rng);
                Run(() => property(a), seed, i, () => Describe.Value(a));
            }
        }

        public static void ForAll<A, B>(Gen<A> genA, Gen<B> genB, Action<A, B> property, int cases = DefaultCases, ulong seed = DefaultSeed)
        {
            var rng = new Rng(seed);
            for (var i = 0; i < cases; i++)
            {
                var a = genA(rng);
                var b = genB(rng);
                Run(() => property(a, b), seed, i, () => Describe.Value(a) + ", " + Describe.Value(b));
            }
        }

        public static void ForAll<A, B, C>(Gen<A> genA, Gen<B> genB, Gen<C> genC, Action<A, B, C> property, int cases = DefaultCases, ulong seed = DefaultSeed)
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
