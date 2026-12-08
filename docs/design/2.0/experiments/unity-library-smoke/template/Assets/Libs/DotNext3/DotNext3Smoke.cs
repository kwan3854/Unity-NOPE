using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DotNext;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class DotNext3Smoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new DotNext3Smoke());

        public override string Name => "DotNext3";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                // DotNext 3.3.1 (last netstandard2.1 version) only has Result<T> (Exception-backed), not Result<T, TError>.
                var r = new Result<int>(20).Convert(x => x * 2).Convert(x => x + 2);
                var f = new Result<int>(new InvalidOperationException("missing")).Convert(x => x + 1);
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.IsSuccessful, false, "fail");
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
                var a = new Result<int>(await Gate.Later(15));
                var b = new Result<int>(await Gate.Later(a.Value * 2));
                return Check.Eq(b.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct => new Result<int>(await Gate.Later(1, ct)),
                    r => r.IsSuccessful ? "ok:" + r.Value : "fail:" + r.Error?.GetType().Name));
        }
    }
}
