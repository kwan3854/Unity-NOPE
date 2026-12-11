using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NOPE.Samples.CSharpFunctionalExtensionsInterop;
using NUnit.Framework;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The guide's row "Continuation after real async work": on which thread <c>source.Map(...).Tap(...)</c>, started
    /// on a simulated Unity main thread (a single-threaded SynchronizationContext), runs its last lambda.
    /// </summary>
    /// <remarks>
    /// No timing: every source completes after the chain is built, because the worker waits for a gate that the main
    /// thread opens once the chain exists (or the work is queued only then). Every wait has a timeout and fails with a
    /// message instead of hanging the job. The fixture changes the static Result.Configuration.DefaultConfigureAwait
    /// and restores it in finally; no test of this assembly runs in parallel (AssemblyInfo.cs).
    /// </remarks>
    [NonParallelizable]
    public class ContinuationThreadTests
    {
        private const int Trials = 20;
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        private MainThreadContext _context;
        private SynchronizationContext _previous;
        private bool _savedConfigureAwait;

        [SetUp]
        public void SetUp()
        {
            _savedConfigureAwait = Cfe.Result.Configuration.DefaultConfigureAwait;
            _previous = SynchronizationContext.Current;
            _context = new MainThreadContext();
            SynchronizationContext.SetSynchronizationContext(_context);
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(_previous);
            Cfe.Result.Configuration.DefaultConfigureAwait = _savedConfigureAwait;
            _context.Dispose();
        }

        [Test]
        public void Cfe_Default_ContinuesOnTheWorker_AfterTaskRun()
        {
            Assert.That(Cfe.Result.Configuration.DefaultConfigureAwait, Is.False, "CFE's default");
            ExpectEveryTrial(offMain: true, gate => CfeChain(CfeTaskRun(gate)));
        }

        [Test]
        public void Cfe_ConfigureAwaitTrue_ReturnsToTheMainThread_AfterTaskRun()
        {
            try
            {
                Cfe.Result.Configuration.DefaultConfigureAwait = true;
                ExpectEveryTrial(offMain: false, gate => CfeChain(CfeTaskRun(gate)));
            }
            finally
            {
                Cfe.Result.Configuration.DefaultConfigureAwait = _savedConfigureAwait;
            }
        }

        [Test]
        public void Cfe_Default_ContinuesOnTheWorker_AfterACompletionSourceCompletedThere()
        {
            ExpectEveryTrial(offMain: true, gate =>
            {
                var source = new TaskCompletionSource<Cfe.Result<int, string>>();
                var chain = CfeChain(source.Task);
                CompleteOnWorker(gate, () => source.TrySetResult(Cfe.Result.Success<int, string>(42)));
                return chain;
            });
        }

        [Test]
        public void Cfe_ConfigureAwaitTrue_ReturnsToTheMainThread_AfterACompletionSourceCompletedOnAWorker()
        {
            try
            {
                Cfe.Result.Configuration.DefaultConfigureAwait = true;
                ExpectEveryTrial(offMain: false, gate =>
                {
                    var source = new TaskCompletionSource<Cfe.Result<int, string>>();
                    var chain = CfeChain(source.Task);
                    CompleteOnWorker(gate, () => source.TrySetResult(Cfe.Result.Success<int, string>(42)));
                    return chain;
                });
            }
            finally
            {
                Cfe.Result.Configuration.DefaultConfigureAwait = _savedConfigureAwait;
            }
        }

        [Test]
        public void Nope_AsUniTask_ReturnsToTheMainThread_AfterTaskRun()
        {
            ExpectEveryTrial(offMain: false, gate =>
            {
                var source = Task.Run(() =>
                {
                    Pass(gate);
                    return Nope.Result.Result<int, string>.Success(42);
                });
                return NopeChain(source.AsUniTask());
            });
        }

        [Test]
        public void Nope_ContinuesOnTheWorker_AfterAUniTaskCompletionSourceCompletedThere()
        {
            ExpectEveryTrial(offMain: true, gate =>
            {
                var source = new UniTaskCompletionSource<Nope.Result.Result<int, string>>();
                var chain = NopeChain(source.Task);
                CompleteOnWorker(gate, () => source.TrySetResult(Nope.Result.Result<int, string>.Success(42)));
                return chain;
            });
        }

        [Test]
        public void Nope_ContinuesOnTheThreadPool_AfterAStepThatSwitchedToIt()
        {
            ExpectEveryTrial(offMain: true, gate => NopeChain(ParseOnThreadPool(gate)));
        }

        [Test]
        public void Sample_ToNope_ReturnsToTheMainThread_AfterTaskRun()
        {
            // The interop sample's Task-to-UniTask conversion, followed by NOPE operators.
            ExpectEveryTrial(offMain: false, gate => NopeChain(CfeTaskRun(gate).ToNope()));
        }

        [Test]
        public void AsUniTask_ThrowsWithoutASynchronizationContext()
        {
            var task = Task.FromResult(Nope.Result.Result<int, string>.Success(42));
            Task<Nope.Result.Result<int, string>> converted;
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // a worker thread
            try
            {
                Assert.Throws<InvalidOperationException>(() => task.AsUniTask());
                converted = task.AsUniTask(false).AsTask();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            // A blocking wait: AsUniTask(false) completes on the thread pool and posts nothing to this thread's context.
            Assert.That(converted.Wait(Timeout), Is.True, "AsUniTask(false) did not complete within " + Timeout.TotalSeconds + " s");
            Assert.That(converted.GetAwaiter().GetResult().Value, Is.EqualTo(42));
        }

        [Test]
        public void BothLibraries_ContinueInline_WhenTheSourceIsAlreadyComplete()
        {
            ExpectEveryTrial(offMain: false, gate =>
            {
                gate.Set();
                return CfeChain(Task.FromResult(Cfe.Result.Success<int, string>(42)));
            });
            ExpectEveryTrial(offMain: false, gate =>
            {
                gate.Set();
                return NopeChain(UniTask.FromResult(Nope.Result.Result<int, string>.Success(42)));
            });
        }

        // ---------- the chains: source.Map(...).Tap(record) ----------

        private static int _lambdaThread;

        private static Task CfeChain(Task<Cfe.Result<int, string>> source) =>
            source.Map(v => v + 1).Tap(_ => _lambdaThread = Environment.CurrentManagedThreadId);

        private static Task NopeChain(UniTask<Nope.Result.Result<int, string>> source) =>
            source.Map(v => v + 1).Tap(_ => _lambdaThread = Environment.CurrentManagedThreadId).AsTask();

        private static Task<Cfe.Result<int, string>> CfeTaskRun(ManualResetEventSlim gate) =>
            Task.Run(() =>
            {
                Pass(gate);
                return Cfe.Result.Success<int, string>(42);
            });

        private static async UniTask<Nope.Result.Result<int, string>> ParseOnThreadPool(ManualResetEventSlim gate)
        {
            await UniTask.SwitchToThreadPool();
            Pass(gate);
            return Nope.Result.Result<int, string>.Success(42);
        }

        // ---------- the harness ----------

        private static void Pass(ManualResetEventSlim gate)
        {
            if (!gate.Wait(Timeout))
                throw new TimeoutException("the worker waited " + Timeout.TotalSeconds + " s for the chain to be built");
        }

        private static void CompleteOnWorker(ManualResetEventSlim gate, Action complete)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Pass(gate);
                complete();
            });
        }

        private void ExpectEveryTrial(bool offMain, Func<ManualResetEventSlim, Task> start)
        {
            int main = Environment.CurrentManagedThreadId;
            for (int trial = 1; trial <= Trials; trial++)
            {
                _lambdaThread = -1;
                using var gate = new ManualResetEventSlim(false);
                var chain = start(gate);
                gate.Set(); // the chain exists: the source may complete now
                _context.PumpUntil(chain, Timeout, "trial " + trial + ": the chain did not complete");
                chain.GetAwaiter().GetResult(); // rethrows a failure of the chain

                Assert.That(_lambdaThread, Is.Not.EqualTo(-1), "trial " + trial + ": the Tap lambda did not run");
                if (offMain)
                    Assert.That(_lambdaThread, Is.Not.EqualTo(main), "trial " + trial + ": the Tap lambda ran on the main thread");
                else
                    Assert.That(_lambdaThread, Is.EqualTo(main), "trial " + trial + ": the Tap lambda ran off the main thread");
            }
        }

        /// <summary>Unity's main thread, simplified: posted work runs when the thread pumps.</summary>
        private sealed class MainThreadContext : SynchronizationContext, IDisposable
        {
            private static readonly SendOrPostCallback Wake = _ => { };

            private readonly BlockingCollection<(SendOrPostCallback Callback, object State)> _queue =
                new BlockingCollection<(SendOrPostCallback, object)>();

            public override void Post(SendOrPostCallback d, object state) => _queue.Add((d, state));

            public override SynchronizationContext CreateCopy() => this;

            /// <summary>
            /// Runs posted work until <paramref name="chain"/> completes. Its completion posts a no-op that wakes the
            /// pump, so a chain that completes on another thread ends the wait at once, without a poll interval.
            /// </summary>
            public void PumpUntil(Task chain, TimeSpan timeout, string message)
            {
                _ = chain.ContinueWith(_ => WakeUp(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                var clock = Stopwatch.StartNew();
                while (!chain.IsCompleted)
                {
                    var left = timeout - clock.Elapsed;
                    if (left <= TimeSpan.Zero)
                        Assert.Fail(message + " within " + timeout.TotalSeconds + " s");
                    if (_queue.TryTake(out var work, left))
                        work.Callback(work.State);
                }

                while (_queue.TryTake(out var rest))
                    rest.Callback(rest.State);
            }

            public void Dispose() => _queue.Dispose();

            private void WakeUp()
            {
                try
                {
                    _queue.Add((Wake, null));
                }
                catch (ObjectDisposedException)
                {
                    // The test has ended (it timed out) and disposed the queue: there is no pump left to wake.
                }
            }
        }
    }
}
