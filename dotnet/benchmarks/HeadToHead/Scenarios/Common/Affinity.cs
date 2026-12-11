// Thread affinity after background work (positioning.md 4.5 and 8.1): on which thread does the next step of a pipeline
// run when its source completes on another thread? Not timed: each probe starts a short pipeline on a simulated main
// thread (a single-threaded SynchronizationContext, as Unity's main thread has one) and counts, over Trials runs, how
// often the step ran off the main thread. The answer depends on how the source completes, not only on the library, so
// every variant also runs the hand-written twins below: plain awaits with nothing in between.
//
// Each variant has a class NOPE.HeadToHead.Probes with `public static List<ProbeSpec> Specs()`, its probes in order, and
// `public static string[] Run()`, which the head-to-head host calls (`probe`): one line per probe,
// "id<TAB>source<TAB>code<TAB>off-main<TAB>trials". The Unity players run the same specs on their real main thread
// (OnMainThread, #86 phase 2b): Unity's own SynchronizationContext and player loop, frames running while a trial waits.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace NOPE.HeadToHead
{
    /// <summary>One probe, as <see cref="Affinity.Probe(ProbeSpec)"/> and <see cref="Affinity.OnMainThread"/> run it.</summary>
    public sealed class ProbeSpec
    {
        /// <param name="id">The probe's id: hand.*, nope.* or cfe.*.</param>
        /// <param name="source">How the awaited step completes (TaskRun, TaskSource, ...).</param>
        /// <param name="code">The code under test: hand-written, or a library on a task type.</param>
        /// <param name="start">Starts one trial: gets the action its step calls with the thread it runs on.</param>
        /// <param name="before">A setting the probe needs, applied right before its trials (CFE's
        /// DefaultConfigureAwait); null for none.</param>
        public ProbeSpec(string id, string source, string code, Func<Action<int>, Task> start, Action before = null)
        {
            Id = id;
            Source = source;
            Code = code;
            Start = start;
            Before = before;
        }

        public string Id { get; }

        public string Source { get; }

        public string Code { get; }

        public Func<Action<int>, Task> Start { get; }

        public Action Before { get; }
    }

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

            return Line(id, source, code, offMain);
        }

        /// <summary>Runs one probe on a simulated main thread, after its <see cref="ProbeSpec.Before"/>.</summary>
        public static string Probe(ProbeSpec probe)
        {
            probe.Before?.Invoke();
            return Probe(probe.Id, probe.Source, probe.Code, probe.Start);
        }

        /// <summary>
        /// The probes on the thread that drives the returned enumerator, a Unity player's main thread (#86 phase 2b):
        /// each trial starts its pipeline there, then the enumerator yields (null: one frame) until the pipeline has
        /// completed, so Unity's player loop and its SynchronizationContext run in between, as in a game. Adds one line
        /// per probe to <paramref name="lines"/>; a trial that has not completed after <see cref="DeadlineMs"/> throws.
        /// Nothing here blocks the thread: a continuation posted to it runs in a later frame.
        /// </summary>
        public static IEnumerator OnMainThread(IReadOnlyList<ProbeSpec> probes, List<string> lines)
        {
            foreach (var probe in probes)
            {
                probe.Before?.Invoke();
                var offMain = 0;
                for (var i = 0; i < Trials; i++)
                {
                    var main = Environment.CurrentManagedThreadId;
                    var thread = -1;
                    var chain = probe.Start(t => thread = t);
                    var clock = Stopwatch.StartNew();
                    while (!chain.IsCompleted)
                    {
                        if (clock.ElapsedMilliseconds > DeadlineMs)
                        {
                            throw new TimeoutException("the probe " + probe.Id + " did not complete within " + DeadlineMs
                                + " ms of frames: its pipeline never resumed");
                        }

                        yield return null;
                    }

                    chain.GetAwaiter().GetResult();
                    if (thread != main) offMain++;
                }

                lines.Add(Line(probe.Id, probe.Source, probe.Code, offMain));
            }
        }

        /// <summary>The hand-written twins, in every variant.</summary>
        public static List<ProbeSpec> HandSpecs()
        {
            return new List<ProbeSpec>
            {
                new ProbeSpec("hand.task.run", TaskRun, "hand-written async Task", r => HandOverTaskRun(r)),
                new ProbeSpec("hand.task.source", TaskSource, "hand-written async Task", r => HandOverTaskSource(r)),
                new ProbeSpec("hand.unitask.source", UniTaskSource, "hand-written async UniTask", r => HandOverUniTaskSource(r).AsTask()),
                new ProbeSpec("hand.unitask.pool", SwitchToThreadPool, "hand-written async UniTask", r => HandOverThreadPool(r).AsTask()),
            };
        }

        private static string Line(string id, string source, string code, int offMain)
        {
            return string.Join("\t", id, source, code, offMain.ToString(CultureInfo.InvariantCulture),
                Trials.ToString(CultureInfo.InvariantCulture));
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
