// The known collisions of NOPE with R3 (docs/design/04-ecosystem-coexistence.md, E-1), pinned (#109). Compiled only
// with -p:NopeCoexistenceProbe=true: R3 and NOPE's namespaces imported, without the two aliases of the documentation.
// Each marked line must fail with the error it names, once, and every other line must compile
// (.github/scripts/check_expected_errors.py). A marked line that compiles, or an unmarked line that fails, means that
// the collisions changed: update the documentation (README, "R3 in the same file"; E-1) and this file.
#if NOPE_COEXISTENCE_PROBE
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using R3;

namespace Coexistence.Collisions
{
    public static class WithoutTheAliases
    {
        public static void Pins(Observable<Maybe<int>> stream)
        {
            // Unit (NOPE.Runtime.Core.Unit and R3.Unit) in a type position and as a value.
            _ = default(Unit); // expect CS0104
            Result<Unit, string> unit = default; // expect CS0104
            _ = Unit.Value; // expect CS0104

            // Result (NOPE.Runtime.Core.Result.Result, which holds the factories, and R3.Result): every factory call.
            Result<int, string> ok = 1;
            _ = Result.Of(() => 1, exception => exception.Message); // expect CS0104
            _ = Result.SuccessIf(true, 1, "error"); // expect CS0104
            _ = Result.FailureIf(false, 1, "error"); // expect CS0104
            _ = Result.Combine(ok, ok); // expect CS0104
            _ = Result.CombineValues(ok, ok); // expect CS0104

            // What compiles without the aliases: the generic Result<T, E> has no rival, and NOPE's Select and Where
            // take a Maybe<T>, R3's an Observable<T>.
            _ = ok.Map(x => x + 1);
            _ = stream.Select(maybe => maybe.Select(x => x + 1)).Where(maybe => maybe.Where(x => x > 0).HasValue);
            _ = unit;
        }
    }
}
#endif
