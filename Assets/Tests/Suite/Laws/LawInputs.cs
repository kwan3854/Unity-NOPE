using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// The generated inputs of the law tests (docs/testing/test-architecture.md, sections 6 and 7). Every law runs
    /// 200 cases of the fixed seed, and asserts the checksum of the inputs it drew; the nightly .NET run draws
    /// 5000 cases of a random seed (NOPE_TEST_SEED, NOPE_TEST_CASES).
    /// </summary>
    internal static class LawInputs
    {
        /// <summary>A value-type value and a reference-type error that is never null.</summary>
        public static readonly Gen<Result<int, string>> ResultIntStr = Gens.Result(Gens.Int, Gens.Str);

        /// <summary>A reference-type value, null included, and a value-type error.</summary>
        public static readonly Gen<Result<string, int>> ResultStrInt = Gens.Result(Gens.StrOrNull, Gens.Int);

        public static readonly Gen<Maybe<int>> MaybeInt = Gens.Maybe(Gens.Int);

        /// <summary>Maybe.From(null) is None, so a null draw is one more None.</summary>
        public static readonly Gen<Maybe<string>> MaybeStr = Gens.Maybe(Gens.StrOrNull);

        public static readonly Gen<Result<int, string>[]> ResultArrays = Gens.ArrayOf(ResultIntStr);

        public static readonly Gen<Maybe<int>[]> MaybeArrays = Gens.ArrayOf(MaybeInt);

        /// <summary>
        /// Few distinct values, so the equality laws see equal pairs and chains often: a null and a non-null value,
        /// and the error 0, which is also the default of the error type.
        /// </summary>
        public static readonly Gen<Result<string, int>> FewResultStrInt = Gens.Result(Gens.OneOf<string>(null, "", "a"), Gens.OneOf(0, 1));

        /// <summary>
        /// The value and the error have one type, so a success and a failure can carry equal payloads (and have equal
        /// hash codes, #62) without being equal.
        /// </summary>
        public static readonly Gen<Result<int, int>> FewResultIntInt = Gens.Result(Gens.OneOf(0, 1), Gens.OneOf(0, 1));

        /// <summary>Few distinct values; From(0) has the hash code of None and is not equal to it.</summary>
        public static readonly Gen<Maybe<int>> FewMaybeInt = Gens.Maybe(Gens.OneOf(0, 1, 2));

        /// <summary>Functions of a whole Result (Result.Finally) that depend on its state and on its payload.</summary>
        public static readonly Gen<NamedFunc<Result<int, string>, string>> ResultFold = rng =>
        {
            var onValue = Gens.IntFunc(rng);
            var onError = Gens.StrFunc(rng);
            return new NamedFunc<Result<int, string>, string>(
                "r => r.IsSuccess ? \"S:\" + (" + onValue.Name + ")(r.Value) : \"F:\" + (" + onError.Name + ")(r.Error)",
                r => r.IsSuccess ? "S:" + Describe.Value(onValue.Invoke(r.Value)) : "F:" + onError.Invoke(r.Error));
        };
    }
}
