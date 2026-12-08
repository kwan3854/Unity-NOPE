using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using UnityEngine;

namespace Smoke.Libs
{
    public sealed class CfeSmoke : LibrarySmoke
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SmokeRegistry.Add(new CfeSmoke());

        public override string Name => "CFE";

        public override IEnumerable<SmokeStep> Steps()
        {
            yield return SmokeStep.S("sync_result", () =>
            {
                var r = Result.Success<int, ErrCode>(20)
                    .Map(x => x * 2)
                    .Bind(x => Result.Success<int, ErrCode>(x + 2));
                var f = Result.Failure<int, ErrCode>(new ErrCode(404, "missing"))
                    .Map(x => x + 1);
                return Check.Eq(r.Value, 42, "ok") + "," + Check.Eq(f.Error.Code, 404, "err");
            });

            yield return SmokeStep.S("validation", () =>
            {
                var c = Result.Combine(
                    Result.Failure("a"),
                    Result.Failure("b"));
                return Check.Eq(c.Error, "a, b", "combined");
            });

            yield return SmokeStep.S("optional", () =>
            {
                var m = Maybe<int>.From(7).Map(x => x * 3).GetValueOrDefault(-1);
                var n = Maybe<int>.None.GetValueOrDefault(99);
                return Check.Eq(m, 21, "some") + "," + Check.Eq(n, 99, "none");
            });

            yield return SmokeStep.A("async_chain", async () =>
            {
                var r = await Result.Success<int, ErrCode>(10)
                    .Map(async x => await Gate.Later(x + 5))
                    .Bind(async x => Result.Success<int, ErrCode>(await Gate.Later(x * 2)));
                return Check.Eq(r.Value, 30, "async");
            });

            yield return SmokeStep.A("async_cancel", () =>
                Gate.CancelWhileSuspended(
                    ct => Result.Try(() => Gate.Later(1, ct), ex => ex.GetType().Name),
                    r => r.IsSuccess ? "ok:" + r.Value : "fail:" + r.Error));

#if UNITY_7000_0_OR_NEWER
            yield return SmokeStep.A("valuetask_u7", async () =>
            {
                // CFE puts ValueTask extensions in a separate namespace (CSharpFunctionalExtensions.ValueTasks)
                // specifically because importing both Task & ValueTask extensions triggers CS0121 on async lambdas.
                ValueTask<Result<int, ErrCode>> vt = ValueTask.FromResult(Result.Success<int, ErrCode>(21));
                var r = await CSharpFunctionalExtensions.ValueTasks.AsyncResultExtensionsLeftOperand.Map(vt, x => x * 2);
                return Check.Eq(r.Value, 42, "vt");
            });
#else
            yield return SmokeStep.NA("valuetask_u7", "CFE netstandard2.0 asset has no ValueTask API");
#endif
        }
    }
}
