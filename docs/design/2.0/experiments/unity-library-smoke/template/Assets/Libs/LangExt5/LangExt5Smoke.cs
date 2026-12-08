using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LanguageExt;
using LanguageExt.Common;
using UnityEngine;
using static LanguageExt.Prelude;

namespace Smoke.Libs
{
    public sealed class LangExt5Smoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new LangExt5Smoke());

        public override string Name => "LangExt5";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                var e = Right<ErrCode, int>(20).Map(x => x * 2).Bind(x => Right<ErrCode, int>(x + 2));
                var f = FinFail<int>(Error.New(404, "missing")).Map(x => x + 1);
                var ok = e.Match(Right: v => v, Left: _ => -1);
                var code = f.Match(Succ: _ => 0, Fail: err => err.Code);
                return Check.Eq(ok, 42, "ok") + "," + Check.Eq(code, 404, "err");
            });

            yield return SmokeStep.S("validation", () =>
            {
                Validation<Error, int> a = Fail<Error, int>(Error.New("a"));
                Validation<Error, int> b = Fail<Error, int>(Error.New("b"));
                var v = (a, b).Apply((x, y) => x + y).As();
                var text = v.Match(Succ: _ => "", Fail: err => err.Message);
                return "validation=" + text;
            });

            yield return SmokeStep.S("optional", () =>
            {
                var some = Some(7).Map(x => x * 3).IfNone(-1);
                var none = Option<int>.None.IfNone(99);
                return Check.Eq(some, 21, "some") + "," + Check.Eq(none, 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                var eff =
                    from a in Eff.lift(() => Gate.Later(10))
                    from b in Eff.lift(() => Gate.Later(a + 5))
                    select b * 2;
                var fin = await eff.RunAsync();
                return Check.Eq(fin.Match(Succ: x => x, Fail: _ => -1), 30, "eff");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct => await Eff.lift(() => Gate.Later(1, ct)).RunAsync(EnvIO.New(null, ct)),
                    fin => fin.Match(Succ: v => "ok:" + v, Fail: e => "fail:" + e.GetType().Name + ":" + e.Message)));

            yield return SmokeStep.S("aot_hkt_traits", () =>
            {
                // Exercises LanguageExt v5 static abstract interface member higher-kinded dispatch (K<F, A>)
                var fin = FinSucc(10).Map(x => x + 32);
                return Check.Eq(fin.Match(Succ: v => v, Fail: _ => -1), 42, "hkt");
            });
        }
    }
}
