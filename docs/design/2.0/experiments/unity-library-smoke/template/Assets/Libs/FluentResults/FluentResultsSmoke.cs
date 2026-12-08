using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentResults;
using FluentResults.Extensions;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class FluentResultsSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new FluentResultsSmoke());

        public override string Name => "FluentResults";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                var r = Result.Ok(20).Map(x => x * 2).Bind(x => Result.Ok(x + 2));
                var f = Result.Fail<int>(new Error("missing").WithMetadata("Code", 404)).Map(x => x + 1);
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.Errors[0].Message, "missing", "err");
            });

            yield return SmokeStep.S("validation", () =>
            {
                var merged = Result.Merge(Result.Fail("a"), Result.Fail("b"));
                return Check.Eq(merged.Errors.Count, 2, "errors");
            });

            yield return SmokeStep.NA("optional", "FluentResults has no Optional/Maybe type");

            yield return SmokeStep.A("async_chain", async () =>
            {
                // FluentResults 4.0.0 overloads Bind on both Func<T, Task<Result<U>>> and Func<T, ValueTask<Result<U>>>,
                // so a bare async lambda triggers CS0121 ambiguity and needs an explicit delegate type.
                Func<int, Task<Result<int>>> step1 = async x => Result.Ok(await Gate.Later(x + 5));
                Func<int, Task<Result<int>>> step2 = async x => Result.Ok(await Gate.Later(x * 2));
                var r = await Result.Ok(10).Bind(step1).Bind(step2);
                return Check.Eq(r.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    ct => Result.Try(() => Gate.Later(1, ct), ex => new ExceptionalError(ex)),
                    r => r.IsSuccess ? "ok:" + r.Value : "fail:" + r.Errors[0].GetType().Name + ":" + r.Errors[0].Message));
        }
    }
}
