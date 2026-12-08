using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.TestKit
{
    /// <summary>A generator is a function of the random source.</summary>
    public delegate T Gen<out T>(Rng rng);

    /// <summary>A function that prints as its source text, so a counterexample is readable.</summary>
    public sealed class NamedFunc<TIn, TOut>
    {
        public NamedFunc(string name, Func<TIn, TOut> invoke)
        {
            Name = name;
            Invoke = invoke;
        }

        public string Name { get; }

        public Func<TIn, TOut> Invoke { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Generators for the property tests. Plain generic methods with closed type arguments at the
    /// call site: nothing is discovered by reflection, so they run under IL2CPP.
    /// </summary>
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

        /// <summary>int -> int functions that all depend on their argument, so a wrong argument is visible.</summary>
        public static readonly Gen<NamedFunc<int, int>> IntFunc = rng =>
        {
            var k = rng.Next(9) - 4;
            var factor = k == 0 ? 5 : k;
            switch (rng.Next(4))
            {
                case 0: return new NamedFunc<int, int>("x => x + " + k, x => unchecked(x + k));
                case 1: return new NamedFunc<int, int>("x => x * " + factor + " + 1", x => unchecked(x * factor + 1));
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

        /// <summary>One draw in three is a failure.</summary>
        public static Gen<Result<T, E>> Result<T, E>(Gen<T> value, Gen<E> error)
        {
            return rng => rng.Next(3) == 0
                ? NOPE.Runtime.Core.Result.Result<T, E>.Failure(error(rng))
                : NOPE.Runtime.Core.Result.Result<T, E>.Success(value(rng));
        }

        /// <summary>One draw in three is None.</summary>
        public static Gen<Maybe<T>> Maybe<T>(Gen<T> value)
        {
            return rng => rng.Next(3) == 0
                ? NOPE.Runtime.Core.Maybe.Maybe<T>.None
                : NOPE.Runtime.Core.Maybe.Maybe<T>.From(value(rng));
        }
    }
}
