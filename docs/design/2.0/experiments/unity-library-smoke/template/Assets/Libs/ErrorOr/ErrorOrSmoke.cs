using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ErrorOr;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class ErrorOrSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new ErrorOrSmoke());

        public override string Name => "ErrorOr";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                ErrorOr<int> ok = 20;
                var r = ok.Then(x => x * 2).Then(x => x + 2);
                ErrorOr<int> f = Error.NotFound("E404", "missing");
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.FirstError.Code, "E404", "err");
            });

            yield return SmokeStep.S("validation", () =>
            {
                ErrorOr<int> f = new List<Error>
                {
                    Error.Validation("Name", "a"),
                    Error.Validation("Level", "b"),
                };
                return Check.Eq(f.Errors.Count, 2, "errors");
            });

            yield return SmokeStep.NA("optional", "ErrorOr has no Optional/Maybe type");

            yield return SmokeStep.A("async_chain", async () =>
            {
                ErrorOr<int> start = 10;
                var r = await start
                    .ThenAsync(async x => await Gate.Later(x + 5))
                    .ThenAsync(async x => await Gate.Later(x * 2));
                return Check.Eq(r.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    async ct =>
                    {
                        ErrorOr<int> start = 1;
                        return await start.ThenAsync(async x => await Gate.Later(x, ct));
                    },
                    r => r.IsError ? "fail:" + r.FirstError.Code : "ok:" + r.Value));
        }
    }
}
