// Thread affinity after background work (positioning.md 4.5 and 8.1): on which thread does the next step of a pipeline
// run when its source completes on another thread? Not timed: each probe starts a short pipeline on a simulated main
// thread (a single-threaded SynchronizationContext, as Unity's main thread has one) and counts, over Trials runs, how
// often the step ran off the main thread. The answer depends on how the source completes, not only on the library, so
// every variant also runs the hand-written twins below: plain awaits with nothing in between.
//
// Each variant has a class NOPE.HeadToHead.Probes with `public static string[] Run()`, which the head-to-head host calls
// (`probe`): one line per probe, "id<TAB>source<TAB>code<TAB>off-main<TAB>trials". The Unity players will run the same
// probes on the real main thread.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace NOPE.HeadToHead
{
    public static class Affinity
    {
        public const int Trials = 20;

        /// <summary>How long the background work takes: long enough that the pipeline is built before it ends.</summary>
        public const int WorkMs = 15;

        /// <summary>
        /// The longest one trial may take, hundreds of times <see cref="WorkMs"/>. The probes run inside the required .NET
        /// CI job (Tests/), so a pipeline whose continuation never runs fails the probe loudly instead of hanging the job.
        /// </summary>
        public const int DeadlineMs = 10000;

        public const string TaskRun = "Task.Run(...)";
        public const string TaskRunAsUniTask = "Task.Run(...).AsUniTask()";
        public const string TaskSource = "TaskCompletionSource.TrySetResult on a pool thread";
        public const string TaskSourceAsValueTask = "TaskCompletionSource.TrySetResult on a pool thread, awaited as a ValueTask";
        public const string UniTaskSource = "UniTaskCompletionSource.TrySetResult on a pool thread";
        public const string SwitchToThreadPool = "a step that awaits UniTask.SwitchToThreadPool()";

        /// <summary>
        /// Runs <paramref name="start"/> <see cref="Trials"/> times on a simulated main thread; <paramref name="start"/> gets
        /// the action its step calls with the thread it runs on and returns the pipeline as a Task. Returns the probe's
        /// line.
        /// </summary>
        public static string Probe(string id, string source, string code, Func<Action<int>, Task> start)
        {
            return Probe(id, source, code, start, DeadlineMs);
        }

        /// <summary><see cref="Probe(string, string, string, Func{Action{int}, Task})"/> with another deadline per trial.</summary>
        public static string Probe(string id, string source, string code, Func<Action<int>, Task> start, int deadlineMs)
        {
            var previous = SynchronizationContext.Current;
            var context = new MainThreadContext();
            SynchronizationContext.SetSynchronizationContext(context);
            var offMain = 0;
            try
            {
                var main = Environment.CurrentManagedThreadId;
                for (var i = 0; i < Trials; i++)
                {
                    var thread = -1;
                    var chain = start(t => thread = t);
                    context.PumpUntil(() => chain.IsCompleted, id, deadlineMs);
                    chain.GetAwaiter().GetResult();
                    if (thread != main) offMain++;
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            return string.Join("\t", id, source, code, offMain.ToString(CultureInfo.InvariantCulture),
                Trials.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>The hand-written twins, in every variant.</summary>
        public static List<string> HandProbes()
        {
            return new List<string>
            {
                Probe("hand.task.run", TaskRun, "hand-written async Task", r => HandOverTaskRun(r)),
                Probe("hand.task.source", TaskSource, "hand-written async Task", r => HandOverTaskSource(r)),
                Probe("hand.unitask.source", UniTaskSource, "hand-written async UniTask", r => HandOverUniTaskSource(r).AsTask()),
                Probe("hand.unitask.pool", SwitchToThreadPool, "hand-written async UniTask", r => HandOverThreadPool(r).AsTask()),
            };
        }

        /// <summary>Background work: parse a save file, decompress, ...</summary>
        public static int Work()
        {
            Thread.Sleep(WorkMs);
            return 42;
        }

        /// <summary>Completes <paramref name="complete"/> on a pool thread after the background work.</summary>
        public static void OnPoolThread(Action<int> complete)
        {
            ThreadPool.QueueUserWorkItem(_ => complete(Work()));
        }

        private static async Task HandOverTaskRun(Action<int> record)
        {
            await Task.Run(Work);
            record(Environment.CurrentManagedThreadId);
        }

        private static async Task HandOverTaskSource(Action<int> record)
        {
            var source = new TaskCompletionSource<int>();
            OnPoolThread(v => source.TrySetResult(v));
            await source.Task;
            record(Environment.CurrentManagedThreadId);
        }

        private static async UniTask HandOverUniTaskSource(Action<int> record)
        {
            var source = new UniTaskCompletionSource<int>();
            OnPoolThread(v => source.TrySetResult(v));
            await source.Task;
            record(Environment.CurrentManagedThreadId);
        }

        private static async UniTask HandOverThreadPool(Action<int> record)
        {
            await UniTask.SwitchToThreadPool();
            Work();
            record(Environment.CurrentManagedThreadId);
        }

        /// <summary>Unity's main thread in miniature: continuations posted to it run when it pumps.</summary>
        private sealed class MainThreadContext : SynchronizationContext
        {
            private readonly BlockingCollection<KeyValuePair<SendOrPostCallback, object>> _queue =
                new BlockingCollection<KeyValuePair<SendOrPostCallback, object>>();

            public override void Post(SendOrPostCallback d, object state)
            {
                _queue.Add(new KeyValuePair<SendOrPostCallback, object>(d, state));
            }

            public void PumpUntil(Func<bool> done, string probe, int deadlineMs)
            {
                var clock = Stopwatch.StartNew();
                while (!done())
                {
                    if (clock.ElapsedMilliseconds > deadlineMs)
                    {
                        throw new TimeoutException("the probe " + probe + " did not complete within " + deadlineMs
                            + " ms: its pipeline never resumed, so the probe fails instead of waiting for ever");
                    }

                    if (_queue.TryTake(out var work, 20)) work.Key(work.Value);
                }
            }
        }
    }
}
