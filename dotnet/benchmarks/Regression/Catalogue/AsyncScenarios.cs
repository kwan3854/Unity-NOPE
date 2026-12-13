#if NOPE_UNITASK
// The asynchronous scenarios (A1 to A5). Each is driven to completion synchronously and deterministically, with no
// PlayerLoop and no thread hop, so that what is measured is the library's own overhead and not scheduling latency.
// From docs/design/experiments/NopeAudit/src/Scenarios/Scenarios.cs.
using System;
using System.Collections.Generic;
#if NOPE_SINCE_1_8_0
using System.Threading;
#endif
using Cysharp.Threading.Tasks;
using NOPE.Regression.Harness;
using NOPE.Runtime.Core.Result;

namespace NOPE.Regression.Catalogue
{
    public sealed partial class Scenarios
    {
        private AutoResetUniTaskCompletionSource<Result<int, ErrorCode>> _pendingIo;
        private Func<int, UniTask<Result<int, ErrorCode>>> _startIo; // cached, so that the scenario allocates no delegate itself

        private void AddAsync(List<ScenarioCase> list)
        {
            const ScenarioKind Async = ScenarioKind.Async;
            list.Add(new ScenarioCase("A1", "Async pipeline, source already completed", Async, N, true, AsyncCompleted));
            list.Add(new ScenarioCase("A2", "Async pipeline, source pending", Async, N, true, AsyncPendingSource));
            list.Add(new ScenarioCase("A3", "Async pipeline, one real await mid-chain", Async, N, true, AsyncPendingMid));
            list.Add(new ScenarioCase("A4", "Async MapSafe, source completed", Async, N, true, AsyncMapSafe));
#if NOPE_SINCE_1_8_0
            list.Add(new ScenarioCase("A5", "A1 with a CancellationToken through three steps, state-passing, source completed", Async, N, true, AsyncCancellationToken));
#endif
        }

        private static UniTask<Result<int, ErrorCode>> LoadCached(int i)
        {
            return UniTask.FromResult(Validate(i, 10));
        }

        private static UniTask<Result<int, ErrorCode>> SaveCached(int x)
        {
            return UniTask.FromResult((Result<int, ErrorCode>)(x + 1));
        }

        private static UniTask<int> DivideAsync(int x)
        {
            return UniTask.FromResult(1000 / (x + 1));
        }

        // ---- A1: every awaited task has already completed (a cache hit)

        private static int AsyncCompleted()
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var task = LoadCached(i)
                    .Map(static x => x * 3 + 1)
                    .Bind(static x => SaveCached(x))
                    .Ensure(static x => x >= 0, ErrorCode.Blocked)
                    .Tap(static x => s_sink += x);
                sum += task.GetAwaiter().GetResult().Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }

        // ---- A2: the source is pending when the pipeline is built (a network response that has not arrived)

        private static int AsyncPendingSource()
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var source = AutoResetUniTaskCompletionSource<Result<int, ErrorCode>>.Create();
                var task = source.Task
                    .Map(static x => x * 3 + 1)
                    .Bind(static x => SaveCached(x))
                    .Ensure(static x => x >= 0, ErrorCode.Blocked)
                    .Tap(static x => s_sink += x);
                source.TrySetResult(Validate(i, 10)); // the response arrives
                sum += task.GetAwaiter().GetResult().Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }

        // ---- A3: the source is a cache hit, one step in the middle really waits

        private UniTask<Result<int, ErrorCode>> StartIo(int x)
        {
            _pendingIo = AutoResetUniTaskCompletionSource<Result<int, ErrorCode>>.Create();
            return _pendingIo.Task;
        }

        private int AsyncPendingMid()
        {
            if (_startIo == null) _startIo = StartIo;
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                _pendingIo = null;
                var task = LoadCached(i)
                    .Map(static x => x * 3 + 1)
                    .Bind(_startIo)
                    .Ensure(static x => x >= 0, ErrorCode.Blocked)
                    .Tap(static x => s_sink += x);
                if (_pendingIo != null) _pendingIo.TrySetResult(i);
                sum += task.GetAwaiter().GetResult().Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }

        // ---- A4: async MapSafe on a completed source

        private static int AsyncMapSafe()
        {
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                var task = LoadCached(i).MapSafe(static x => DivideAsync(x), static ex => ErrorCode.Blocked);
                sum += task.GetAwaiter().GetResult().Match(static x => x, static e => -(int)e);
            }

            return sum;
        }
#if NOPE_SINCE_1_8_0

        // ---- A5: A1's pipeline with a CancellationToken that three steps take as their state (#105, #212)

        /// <summary>The token of A5. Created once, so that the scenario allocates nothing itself; never cancelled.</summary>
        private static readonly CancellationTokenSource s_cancellation = new CancellationTokenSource();

        private static UniTask<Result<int, ErrorCode>> SaveCached(int x, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return UniTask.FromCanceled<Result<int, ErrorCode>>(ct);
            return SaveCached(x);
        }

        private static UniTask Record(int x, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return UniTask.FromCanceled(ct);
            s_sink += x;
            return UniTask.CompletedTask;
        }

        // The token reaches each step as the state, so every lambda is static and nothing is captured: Bind and Tap
        // take an asynchronous callback (#105), Ensure a synchronous one on the task (#212). The token is never
        // cancelled, so the checksum is A1's.
        private static int AsyncCancellationToken()
        {
            s_sink = 0;
            var sum = 0;
            var token = s_cancellation.Token;
            for (var i = 0; i < N; i++)
            {
                var task = LoadCached(i)
                    .Map(static x => x * 3 + 1)
                    .Bind(token, static (x, ct) => SaveCached(x, ct))
                    .Ensure(token, static (x, ct) => x >= 0 && !ct.IsCancellationRequested, ErrorCode.Blocked)
                    .Tap(token, static (x, ct) => Record(x, ct));
                sum += task.GetAwaiter().GetResult().Match(static x => x, static e => -(int)e);
            }

            return WithSink(sum);
        }
#endif
    }
}
#endif
