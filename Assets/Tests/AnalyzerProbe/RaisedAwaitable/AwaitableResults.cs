// Analyzer probe (#146): a Result inside UnityEngine.Awaitable. The assembly exists from Unity 2023.1 on
// (define constraint UNITY_2023_1_OR_NEWER), where Awaitable exists. The markers are explained in
// ../Raised/IgnoredResults.cs.
using System;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.AnalyzerProbe.RaisedAwaitable
{
    public sealed class AwaitableResults
    {
        private static async Awaitable<Result<int, string>> SaveAsync()
        {
            await Task.Yield();
            return 1;
        }

        private static Result<int, string> Save() => 1;

        public void Reported()
        {
            // The compiler warns here too, because SaveAsync is an async method of this file (CS4014). It does
            // not when the call goes through an interface or a delegate, so the analyzer reports either way.
#pragma warning disable CS4014
            SaveAsync(); // expect NOPE001
#pragma warning restore CS4014
        }

        public async Awaitable ReportedAwait()
        {
            await SaveAsync(); // expect NOPE001
        }

        public async Awaitable<Result<int, string>> ReportedCatch()
        {
            try
            {
                return await SaveAsync();
            }
            catch (Exception e) // expect NOPE002
            {
                return e.Message;
            }
        }

        public async Awaitable<int> ReportedRead()
        {
            var level = await SaveAsync();
            return level.Value; // expect NOPE003
        }

#if NOPE_AWAITABLE // NOPE's Awaitable overloads exist only in the Awaitable flavor (the UniTask jobs define NOPE_UNITASK instead)
        public async Awaitable<Result<int, string>> ReportedCapture(int bonus)
        {
            return await SaveAsync().Map(x => x + bonus); // expect NOPE004
        }
#endif

        public async Awaitable<Maybe<Texture2D>> ReportedMaybe(Texture2D icon)
        {
            _ = await SaveAsync();
            return icon; // expect NOPE005
        }

#if !NOPE_UNITASK // With NOPE_UNITASK, NOPE's UniTask overloads of Map are candidates, and this assembly does not reference UniTask (CS0012)
        public Result<Awaitable<int>, string> ReportedCallback()
        {
            return Save().Map<int, Awaitable<int>, string>(async x => { await Task.Yield(); return x; }); // expect NOPE006
        }
#endif

        public async Awaitable<Result<int, string>> ReportedDefault()
        {
            await Task.Yield();
            return default(Result<int, string>); // expect NOPE007
        }

        public async Awaitable<Result<int, string>> NotReported()
        {
            _ = await SaveAsync();
            return await SaveAsync();
        }

        public async Awaitable<int> NotReportedRead()
        {
            var level = await SaveAsync();
            return level.IsSuccess ? level.Value : 0;
        }

#if NOPE_AWAITABLE
        public async Awaitable<Result<int, string>> NotReportedCapture(int bonus)
        {
            return await SaveAsync().Map(bonus, (x, b) => x + b);
        }
#endif

        public async Awaitable<Maybe<Texture2D>> NotReportedMaybe(Texture2D icon)
        {
            _ = await SaveAsync();
            return Maybe<Texture2D>.FromAlive(icon);
        }
    }
}
