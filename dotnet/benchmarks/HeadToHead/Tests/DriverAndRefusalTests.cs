extern alias cfe;
extern alias nope;

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Regression.Harness;
using NUnit.Framework;
using NopeDrive = nope::NOPE.HeadToHead.Drive;
using NopeShop = nope::NOPE.HeadToHead.Shop;

namespace NOPE.HeadToHead.Tests
{
    /// <summary>
    /// What would make a number meaningless or a player hang: a driver that blocks on a flow (positioning.md 8.2, trap 3),
    /// a probe that does not report, code compiled without optimization (P-13).
    /// </summary>
    public class DriverAndRefusalTests
    {
        private static readonly int[] OneId = NopeShop.AffordableIds.Take(1).ToArray();

        [Test]
        public void A_UniTask_flow_that_never_completes_fails_instead_of_blocking()
        {
            var never = new UniTaskCompletionSource<int>();
            var e = Assert.Throws<InvalidOperationException>(() => NopeDrive.UniTask(_ => never.Task, OneId, true));
            Assert.That(e.Message, Does.Contain("did not complete"));
        }

        [Test]
        public void A_Task_flow_that_never_completes_fails_instead_of_blocking()
        {
            var never = new TaskCompletionSource<int>();
            var e = Assert.Throws<InvalidOperationException>(() => NopeDrive.Task(_ => never.Task, OneId, true));
            Assert.That(e.Message, Does.Contain("did not complete"));
        }

        [Test]
        public void A_ValueTask_flow_that_never_completes_fails_instead_of_blocking()
        {
            var never = new TaskCompletionSource<int>();
            var e = Assert.Throws<InvalidOperationException>(() => NopeDrive.ValueTask(_ => new ValueTask<int>(never.Task), OneId, true));
            Assert.That(e.Message, Does.Contain("did not complete"));
        }

        [Test]
        public void The_probes_of_both_variants_report_every_trial_and_share_the_hand_written_probes()
        {
            var n = nope::NOPE.HeadToHead.Probes.Run().Select(l => l.Split('\t')).ToList();
            var c = cfe::NOPE.HeadToHead.Probes.Run().Select(l => l.Split('\t')).ToList();
            foreach (var row in n.Concat(c))
            {
                Assert.That(row, Has.Length.EqualTo(5), string.Join("|", row));
                Assert.That(int.Parse(row[4], System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(nope::NOPE.HeadToHead.Affinity.Trials));
                Assert.That(int.Parse(row[3], System.Globalization.CultureInfo.InvariantCulture), Is.InRange(0, nope::NOPE.HeadToHead.Affinity.Trials));
            }

            Assert.That(n.Select(r => r[0]), Is.Unique);
            Assert.That(c.Select(r => r[0]), Is.Unique);
            Assert.That(n.Where(r => r[0].StartsWith("hand.", StringComparison.Ordinal)).Select(r => r[0] + " " + r[1]),
                Is.EqualTo(c.Where(r => r[0].StartsWith("hand.", StringComparison.Ordinal)).Select(r => r[0] + " " + r[1])));
            Assert.That(n.Select(r => r[0]), Has.Some.StartsWith("nope."));
            Assert.That(c.Select(r => r[0]), Has.Some.StartsWith("cfe."));
        }

        [Test]
        public void The_probes_on_a_thread_that_runs_frames_read_as_on_the_simulated_main_thread()
        {
            // Affinity.OnMainThread is what a player runs on its real main thread (#86 phase 2b): it yields a frame while a
            // trial waits instead of pumping a queue. Driven here by a thread that runs the posted continuations between
            // frames, it must give the CoreCLR host's lines, CFE's DefaultConfigureAwait settings included.
            Assert.That(Frames(lines => nope::NOPE.HeadToHead.Affinity.OnMainThread(nope::NOPE.HeadToHead.Probes.Specs(), lines)),
                Is.EqualTo(nope::NOPE.HeadToHead.Probes.Run()));
            Assert.That(Frames(lines => cfe::NOPE.HeadToHead.Affinity.OnMainThread(cfe::NOPE.HeadToHead.Probes.Specs(), lines)),
                Is.EqualTo(cfe::NOPE.HeadToHead.Probes.Run()));
        }

        [Test]
        public void A_probe_whose_pipeline_never_resumes_throws_after_the_deadline()
        {
            // #210 review (M22): a pipeline that never resumes must not keep a player's frames running for ever; the
            // player then writes no probe file and players-run records the probe as failed.
            var never = new TaskCompletionSource<int>();
            var specs = new List<nope::NOPE.HeadToHead.ProbeSpec>
            {
                new nope::NOPE.HeadToHead.ProbeSpec("hand.never", "nothing", "a pipeline that never resumes", _ => never.Task),
            };
            var clock = Stopwatch.StartNew();
            var e = Assert.Throws<InvalidOperationException>(() =>
                Frames(lines => nope::NOPE.HeadToHead.Affinity.OnMainThread(specs, lines), TimeSpan.FromSeconds(60)));
            Assert.That(e.InnerException, Is.TypeOf<TimeoutException>());
            Assert.That(e.InnerException.Message, Does.StartWith("the probe hand.never did not complete within 10000 ms"));
            Assert.That(clock.ElapsedMilliseconds, Is.GreaterThanOrEqualTo(nope::NOPE.HeadToHead.Affinity.DeadlineMs));
        }

        /// <summary>Runs <paramref name="start"/>'s enumerator on a thread of its own, one step per frame; between frames
        /// the thread runs what was posted to its SynchronizationContext, as a player loop runs Unity's.</summary>
        private static string[] Frames(Func<List<string>, IEnumerator> start, TimeSpan? limit = null)
        {
            var lines = new List<string>();
            Exception failure = null;
            var thread = new Thread(() =>
            {
                var context = new FrameContext();
                SynchronizationContext.SetSynchronizationContext(context);
                try
                {
                    var frames = start(lines);
                    while (frames.MoveNext()) context.RunPosted();
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            thread.Start();
            Assert.That(thread.Join(limit ?? TimeSpan.FromMinutes(5)), Is.True, "the probes did not end");
            if (failure != null) throw new InvalidOperationException("the probes failed", failure);
            return lines.ToArray();
        }

        private sealed class FrameContext : SynchronizationContext
        {
            private readonly ConcurrentQueue<KeyValuePair<SendOrPostCallback, object>> _posted =
                new ConcurrentQueue<KeyValuePair<SendOrPostCallback, object>>();

            public override void Post(SendOrPostCallback d, object state)
            {
                _posted.Enqueue(new KeyValuePair<SendOrPostCallback, object>(d, state));
            }

            public void RunPosted()
            {
                Thread.Sleep(1); // a frame takes time
                while (_posted.TryDequeue(out var work)) work.Key(work.Value);
            }
        }

        [Test]
        public void An_assembly_compiled_without_optimization_is_refused()
        {
            var assembly = Dynamic("H2HUnoptimized", DebuggableAttribute.DebuggingModes.Default | DebuggableAttribute.DebuggingModes.DisableOptimizations);
            Assert.That(Variant.IsJitOptimizerDisabled(assembly), Is.True);
            Assert.That(RawResult.Unoptimized(assembly), Does.Contain("compiled without optimization"));
        }

        [Test]
        public void An_assembly_without_a_DebuggableAttribute_is_refused()
        {
            var assembly = Dynamic("H2HNoAttribute", null);
            Assert.That(RawResult.DebuggingModes(assembly), Is.Null);
            Assert.That(RawResult.Unoptimized(assembly), Does.Contain("carries no DebuggableAttribute"));
        }

        [Test]
        public void An_optimized_assembly_is_measured()
        {
            var assembly = Dynamic("H2HOptimized", DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints);
            Assert.That(RawResult.Unoptimized(assembly), Is.Null);
        }

        [Test]
        public void Only_CFEs_variant_names_CFE_as_an_assembly_the_players_measure()
        {
            // Regression/Player/Runtime/PlayerMain.cs (MeasuredAssemblyKey) loads every assembly a variant names this way and
            // refuses to measure it unoptimized (P-13), as it does the variant: CFE in the cfe player, nothing in the nope one.
            var cfeVariant = typeof(cfe::NOPE.HeadToHead.Shop).Assembly;
            var nopeVariant = typeof(NopeShop).Assembly;
            Assert.That(cfeVariant.GetName().Name, Is.EqualTo("NOPE.Regression.H2HCfe"));
            Assert.That(nopeVariant.GetName().Name, Is.EqualTo("NOPE.Regression.H2HNope"));
            Assert.That(Measured(cfeVariant), Is.EqualTo(new[] { "CSharpFunctionalExtensions" }));
            Assert.That(Measured(nopeVariant), Is.Empty);
        }

        private static string[] Measured(Assembly variant) =>
            variant.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Where(m => m.Key == "NopeMeasuredAssembly")
                .Select(m => m.Value)
                .ToArray();

        private static Assembly Dynamic(string name, DebuggableAttribute.DebuggingModes? modes)
        {
            var builder = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run);
            if (modes.HasValue)
            {
                var ctor = typeof(DebuggableAttribute).GetConstructor(new[] { typeof(DebuggableAttribute.DebuggingModes) });
                builder.SetCustomAttribute(new CustomAttributeBuilder(ctor, new object[] { modes.Value }));
            }

            return builder;
        }
    }
}
