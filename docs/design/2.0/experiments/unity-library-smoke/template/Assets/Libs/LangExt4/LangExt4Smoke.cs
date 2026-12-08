using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LanguageExt;
using LanguageExt.Common;
using UnityEngine;
using static LanguageExt.Prelude;

namespace Smoke.Libs
{
    // Tests whether LanguageExt v4 Record/NewType (which uses LanguageExt.IL / System.Reflection.Emit) works under IL2CPP.
    public sealed class SmokeNewId : NewType<SmokeNewId, int>
    {
        public SmokeNewId(int value) : base(value) { }
    }

    public sealed class LangExt4Smoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new LangExt4Smoke());

        public override string Name => "LangExt4";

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
                var v = (Fail<string, int>("a"), Fail<string, int>("b")).Apply((x, y) => x + y);
                var errs = v.Match(Succ: _ => "", Fail: seq => string.Join(",", seq));
                return Check.Eq(errs, "a,b", "validation");
            });

            yield return SmokeStep.S("optional", () =>
            {
                var some = Some(7).Map(x => x * 3).IfNone(-1);
                var none = Option<int>.None.IfNone(99);
                return Check.Eq(some, 21, "some") + "," + Check.Eq(none, 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                var aff =
                    from a in Aff(() => Gate.Later(10).ToValue())
                    from b in Aff(() => Gate.Later(a + 5).ToValue())
                    select b * 2;
                var fin = await aff.Run();
                return Check.Eq(fin.Match(Succ: x => x, Fail: _ => -1), 30, "aff");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct => await Aff(() => Gate.Later(1, ct).ToValue()).Run(),
                    fin => fin.Match(Succ: v => "ok:" + v, Fail: e => "fail:" + e.GetType().Name + ":" + e.Message)));

            yield return SmokeStep.S("aot_newtype_eq", () =>
            {
                var a = SmokeNewId.New(5);
                var b = SmokeNewId.New(5);
                return Check.Eq(a.Equals(b), true, "newtype_eq");
            });
        }
    }
}
