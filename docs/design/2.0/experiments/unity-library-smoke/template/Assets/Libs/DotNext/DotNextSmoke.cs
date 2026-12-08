using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DotNext;
using UnityEngine;

namespace Smoke.Libs
{
    public enum DotNextSmokeErr
    {
        None = 0,
        Missing = 404,
    }

    public sealed class DotNextSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new DotNextSmoke());

        public override string Name => "DotNext";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                // DotNext 6.16.0 (net10.0) has Result<T, TError> where TError : struct, Enum
                var r = new Result<int, DotNextSmokeErr>(20)
                    .Convert(x => x * 2)
                    .Convert(x => new Result<int, DotNextSmokeErr>(x + 2));
                var f = new Result<int, DotNextSmokeErr>(DotNextSmokeErr.Missing).Convert(x => x + 1);
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.Error, DotNextSmokeErr.Missing, "err");
            });

            yield return SmokeStep.NA("validation", "DotNext has no built-in error accumulation");

            yield return SmokeStep.S("optional", () =>
            {
                var some = new Optional<int>(7).Convert(x => x * 3).Or(-1);
                var none = Optional<int>.None.Or(99);
                return Check.Eq(some, 21, "some") + "," + Check.Eq(none, 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                var a = new Result<int, DotNextSmokeErr>(await Gate.Later(15));
                var b = new Result<int, DotNextSmokeErr>(await Gate.Later(a.Value * 2));
                return Check.Eq(b.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct => new Result<int, DotNextSmokeErr>(await Gate.Later(1, ct)),
                    r => r.IsSuccessful ? "ok:" + r.Value : "fail:" + r.Error));
        }
    }
}
