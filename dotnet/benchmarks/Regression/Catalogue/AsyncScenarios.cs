#if NOPE_UNITASK
// The asynchronous scenarios (A1 to A4). Each is driven to completion synchronously and deterministically, with no
// PlayerLoop and no thread hop, so that what is measured is the library's own overhead and not scheduling latency.
// From docs/design/experiments/NopeAudit/src/Scenarios/Scenarios.cs.
using System;
using System.Collections.Generic;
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
            list.Add(new ScenarioCase("A4", "Async MapSafe, source completed", Async, N, false, AsyncMapSafe));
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
    }
}
#endif
