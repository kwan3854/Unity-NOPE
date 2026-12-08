using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Optional;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class OptionalSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new OptionalSmoke());

        public override string Name => "Optional";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                var r = Option.Some<int, ErrCode>(20)
                    .Map(x => x * 2)
                    .FlatMap(x => Option.Some<int, ErrCode>(x + 2));
                var f = Option.None<int, ErrCode>(new ErrCode(404, "missing"))
                    .Map(x => x + 1);
                var ok = r.Match(v => v, _ => -1);
                var code = f.Match(_ => 0, e => e.Code);
                return Check.Eq(ok, 42, "ok") + "," + Check.Eq(code, 404, "err");
            });

            yield return SmokeStep.NA("validation", "Optional (nlkl) has no built-in error accumulation");

            yield return SmokeStep.S("optional", () =>
            {
                var some = 7.Some().Map(x => x * 3).ValueOr(-1);
                var none = Option.None<int>().ValueOr(99);
                return Check.Eq(some, 21, "some") + "," + Check.Eq(none, 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                // Optional (nlkl) has no async operators; async flow stays plain C# around Option.
                var a = Option.Some<int, ErrCode>(await Gate.Later(15));
                if (!a.HasValue) return "err";
                var b = Option.Some<int, ErrCode>(await Gate.Later(a.ValueOr(0) * 2));
                return Check.Eq(b.ValueOr(-1), 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct => Option.Some<int, ErrCode>(await Gate.Later(1, ct)),
                    r => r.Match(v => "ok:" + v, e => "fail:" + e)));
        }
    }
}
