using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ardalis.Result;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class ArdalisSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new ArdalisSmoke());

        public override string Name => "Ardalis";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                var r = Result<int>.Success(20).Map(x => x * 2).Bind(x => Result<int>.Success(x + 2));
                var f = Result<int>.NotFound("missing").Map(x => x + 1);
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.Status, ResultStatus.NotFound, "status");
            });

            yield return SmokeStep.S("validation", () =>
            {
                var inv = Result<int>.Invalid(
                    new ValidationError("Name", "a"),
                    new ValidationError("Level", "b"));
                return Check.Eq(inv.Status, ResultStatus.Invalid, "status") + "," +
                       Check.Eq(inv.ValidationErrors.Count(), 2, "count");
            });

            yield return SmokeStep.NA("optional", "Ardalis.Result has no Optional/Maybe type");

            yield return SmokeStep.A("async_chain", async () =>
            {
                var r = await Result<int>.Success(10)
                    .BindAsync(async x => Result<int>.Success(await Gate.Later(x + 5)))
                    .BindAsync(async x => Result<int>.Success(await Gate.Later(x * 2)));
                return Check.Eq(r.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    ct => Result<int>.Success(1).BindAsync(async x => Result<int>.Success(await Gate.Later(x, ct))),
                    r => r.IsSuccess ? "ok:" + r.Value : "fail:" + r.Status));
        }
    }
}
