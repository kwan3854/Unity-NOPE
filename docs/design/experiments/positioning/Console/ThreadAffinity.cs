// Which thread do pipeline lambdas run on after background work?
// Simulates Unity's main thread with a single-threaded SynchronizationContext.
//
// The answer depends on how the source of the pipeline completes, not only on the library:
//  - CFE awaits with ConfigureAwait(Result.Configuration.DefaultConfigureAwait); the default is false.
//  - NOPE's operators await their source and add nothing: the continuation runs where the source completes.
//    Task.AsUniTask() captures the SynchronizationContext, so a pipeline over it returns to the main thread;
//    a UniTaskCompletionSource completed from a worker thread, or a step that switched to the thread pool,
//    leaves the continuation on that thread.
using System;
using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace PositioningBench
{
    public static class ThreadAffinity
    {
        private sealed class MainThreadContext : SynchronizationContext
        {
            private readonly BlockingCollection<(SendOrPostCallback, object)> _queue =
                new BlockingCollection<(SendOrPostCallback, object)>();

            public override void Post(SendOrPostCallback d, object state) => _queue.Add((d, state));

            public void PumpUntil(Func<bool> done)
            {
                while (!done())
                {
                    if (_queue.TryTake(out var work, 20)) work.Item1(work.Item2);
                }
            }
        }

        private const int Trials = 20;

        public static string Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("### 6. Thread affinity after background work (simulated Unity main thread)");
            sb.AppendLine();
            sb.AppendLine("`source.Map(...).Tap(updateUi)`, started on the main thread: how many of " + Trials
                          + " runs executed the `Tap` lambda off the main thread.");
            sb.AppendLine();
            sb.AppendLine("| The source completes on a worker thread through | Library and setting | Lambda ran off the main thread |");
            sb.AppendLine("|---|---|---:|");

            var previous = SynchronizationContext.Current;
            var ctx = new MainThreadContext();
            SynchronizationContext.SetSynchronizationContext(ctx);
            bool saved = CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait;
            try
            {
                int mainThread = Thread.CurrentThread.ManagedThreadId;
                const string cfeDefault = "CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`)";
                const string cfeTrue = "CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true`";
                const string nope = "NOPE 1.4.1 on UniTask";

                Row(sb, "`Task.Run(...)`", cfeDefault, Count(ctx, mainThread, CfeSteps.OverTaskRun));
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = true;
                Row(sb, "`Task.Run(...)`", cfeTrue, Count(ctx, mainThread, CfeSteps.OverTaskRun));
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = saved;
                Row(sb, "`Task.Run(...).AsUniTask()`", nope, Count(ctx, mainThread, r => NopeSteps.OverTaskRun(r).AsTask()));

                Row(sb, "`TaskCompletionSource.TrySetResult` on a pool thread", cfeDefault, Count(ctx, mainThread, CfeSteps.OverCompletionSource));
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = true;
                Row(sb, "`TaskCompletionSource.TrySetResult` on a pool thread", cfeTrue, Count(ctx, mainThread, CfeSteps.OverCompletionSource));
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = saved;
                Row(sb, "`UniTaskCompletionSource.TrySetResult` on a pool thread", nope, Count(ctx, mainThread, r => NopeSteps.OverCompletionSource(r).AsTask()));
                Row(sb, "a step that does `await UniTask.SwitchToThreadPool()`", nope, Count(ctx, mainThread, r => NopeSteps.OverSwitchToThreadPool(r).AsTask()));
            }
            finally
            {
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = saved;
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            return sb.ToString();
        }

        private static void Row(StringBuilder sb, string source, string library, int offMain)
        {
            sb.AppendLine("| " + source + " | " + library + " | " + offMain + " / " + Trials + " |");
        }

        private static int Count(MainThreadContext ctx, int mainThread, Func<Action<int>, Task> start)
        {
            int offMain = 0;
            for (int i = 0; i < Trials; i++)
            {
                int lambdaThread = -1;
                Task chain = start(t => lambdaThread = t);
                ctx.PumpUntil(() => chain.IsCompleted);
                if (lambdaThread != mainThread) offMain++;
            }
            return offMain;
        }
    }
}

namespace PositioningBench
{
    using CSharpFunctionalExtensions;

    internal static class CfeSteps
    {
        public static Task OverTaskRun(Action<int> record)
        {
            return Task.Run(() =>
                {
                    Thread.Sleep(15); // background work: parse a save file, decompress, ...
                    return Result.Success<int, GameError>(42);
                })
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId)); // "update the UI"
        }

        public static Task OverCompletionSource(Action<int> record)
        {
            // A socket or SDK callback that completes the operation on its own thread.
            var source = new TaskCompletionSource<Result<int, GameError>>();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(15);
                source.TrySetResult(Result.Success<int, GameError>(42));
            });
            return source.Task
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId));
        }
    }
}

namespace PositioningBench
{
    using NOPE.Runtime.Core.Result;

    internal static class NopeSteps
    {
        public static UniTask<Result<int, GameError>> OverTaskRun(Action<int> record)
        {
            return Task.Run(() =>
                {
                    Thread.Sleep(15);
                    return Result<int, GameError>.Success(42);
                })
                .AsUniTask()
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId));
        }

        public static UniTask<Result<int, GameError>> OverCompletionSource(Action<int> record)
        {
            var source = new UniTaskCompletionSource<Result<int, GameError>>();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(15);
                source.TrySetResult(Result<int, GameError>.Success(42));
            });
            return source.Task
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId));
        }

        public static UniTask<Result<int, GameError>> OverSwitchToThreadPool(Action<int> record)
        {
            return ParseOnThreadPool()
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId));
        }

        private static async UniTask<Result<int, GameError>> ParseOnThreadPool()
        {
            await UniTask.SwitchToThreadPool();
            Thread.Sleep(15);
            return Result<int, GameError>.Success(42);
        }
    }
}
