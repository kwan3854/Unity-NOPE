// Which thread do pipeline lambdas run on after background work?
// Simulates Unity's main thread with a single-threaded SynchronizationContext.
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
            sb.AppendLine("`Task.Run(parse).Map(...).Tap(updateUi)`: how many of " + Trials + " runs executed the `Tap` lambda off the main thread.");
            sb.AppendLine();
            sb.AppendLine("| Configuration | Lambda ran off the main thread |");
            sb.AppendLine("|---|---:|");

            var previous = SynchronizationContext.Current;
            var ctx = new MainThreadContext();
            SynchronizationContext.SetSynchronizationContext(ctx);
            try
            {
                int mainThread = Thread.CurrentThread.ManagedThreadId;

                bool saved = CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait;
                sb.AppendLine("| CFE 3.7.0 on Task, default (`DefaultConfigureAwait = false`) | " + CfeOffMain(ctx, mainThread) + " / " + Trials + " |");
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = true;
                sb.AppendLine("| CFE 3.7.0 on Task, `Result.Configuration.DefaultConfigureAwait = true` | " + CfeOffMain(ctx, mainThread) + " / " + Trials + " |");
                CSharpFunctionalExtensions.Result.Configuration.DefaultConfigureAwait = saved;
                sb.AppendLine("| NOPE 1.4.1 on UniTask (`Task.Run(...).AsUniTask()`) | " + NopeOffMain(ctx, mainThread) + " / " + Trials + " |");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            return sb.ToString();
        }

        private static int CfeOffMain(MainThreadContext ctx, int mainThread)
        {
            int offMain = 0;
            for (int i = 0; i < Trials; i++)
            {
                int lambdaThread = -1;
                Task<CSharpFunctionalExtensions.Result<int, GameError>> chain = CfeChain(t => lambdaThread = t);
                ctx.PumpUntil(() => chain.IsCompleted);
                if (lambdaThread != mainThread) offMain++;
            }
            return offMain;
        }

        private static Task<CSharpFunctionalExtensions.Result<int, GameError>> CfeChain(Action<int> record)
        {
            return CfeSteps.Run(record);
        }

        private static int NopeOffMain(MainThreadContext ctx, int mainThread)
        {
            int offMain = 0;
            for (int i = 0; i < Trials; i++)
            {
                int lambdaThread = -1;
                var chain = NopeSteps.Run(t => lambdaThread = t).AsTask();
                ctx.PumpUntil(() => chain.IsCompleted);
                if (lambdaThread != mainThread) offMain++;
            }
            return offMain;
        }
    }

    internal static class CfeSteps
    {
        public static Task<CSharpFunctionalExtensions.Result<int, GameError>> Run(Action<int> record)
        {
            return CfeStepsImpl.Run(record);
        }
    }
}

namespace PositioningBench
{
    using CSharpFunctionalExtensions;

    internal static class CfeStepsImpl
    {
        public static Task<Result<int, GameError>> Run(Action<int> record)
        {
            return Task.Run(() =>
                {
                    Thread.Sleep(15); // background work: parse a save file, decompress, ...
                    return Result.Success<int, GameError>(42);
                })
                .Map(v => v + 1)
                .Tap(v => record(Thread.CurrentThread.ManagedThreadId)); // "update the UI"
        }
    }
}

namespace PositioningBench
{
    using NOPE.Runtime.Core.Result;

    internal static class NopeSteps
    {
        public static UniTask<Result<int, GameError>> Run(Action<int> record)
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
    }
}
