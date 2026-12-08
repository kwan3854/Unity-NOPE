using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OneOf;
using OneOf.Types;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class OneOfSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new OneOfSmoke());

        public override string Name => "OneOf";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                OneOf<int, ErrCode> ok = 42;
                OneOf<int, ErrCode> err = new ErrCode(404, "missing");
                var v = ok.Match(x => x, _ => -1);
                var picked = err.TryPickT0(out _, out var e);
                return Check.Eq(v, 42, "ok") + "," + Check.Eq(picked, false, "picked") + "," + Check.Eq(e.Code, 404, "err");
            });

            yield return SmokeStep.NA("validation", "OneOf has no built-in error accumulation");

            yield return SmokeStep.S("optional", () =>
            {
                OneOf<int, None> some = 21;
                OneOf<int, None> none = new None();
                return Check.Eq(some.Match(x => x, _ => -1), 21, "some") + "," +
                       Check.Eq(none.Match(x => x, _ => 99), 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                OneOf<int, ErrCode> step1 = await Gate.Later(15);
                if (!step1.TryPickT0(out var a, out var e)) return "err:" + e;
                OneOf<int, ErrCode> step2 = await Gate.Later(a * 2);
                return Check.Eq(step2.Match(x => x, _ => -1), 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended<OneOf<int, ErrCode>>(
                    async ct => await Gate.Later(1, ct),
                    r => r.Match(v => "ok:" + v, e => "fail:" + e)));
        }
    }
}
