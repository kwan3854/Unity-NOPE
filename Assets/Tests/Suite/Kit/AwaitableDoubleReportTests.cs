#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NOPE.AwaitableDouble;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The report of the Awaitable double (NOPE.AwaitableDouble.UnobservedAwaitable), on which gate 9 relies
    /// in the Awaitable flavor on .NET: the fault of an async method that nobody read is reported once when
    /// the Awaitable is collected; a fault that was read, a cancellation, and a fault the kit set on an input
    /// are not. Without these tests a double that reports nothing passes every run with 0 reports (review of
    /// #124, R1). Unity's Awaitable reports nothing, so they run only against the double.
    ///
    /// Each test leaks Awaitables in a method of its own, forces two collections, and counts the reports of
    /// its own exception instances. The fixture of gate 9 leaves exactly those instances out
    /// (UnobservedExceptionFixture.Exclude) and still counts any other report. Every test also leaks one
    /// fault that must be reported, so a test whose collection reported nothing fails instead of passing.
    /// </summary>
    [Category("DotnetOnly")]
    public sealed class AwaitableDoubleReportTests
    {
        [Test]
        public void AnAsyncMethodFaultNobodyReads_IsReportedOnce()
        {
            var afterASuspension = new InvalidOperationException("fault after a suspension, never read");
            var beforeTheFirstSuspension = new InvalidOperationException("fault before the first suspension, never read");

            var reports = ReportsOf(() =>
            {
                DropAFaultAfterASuspension(afterASuspension);
                DropAFaultBeforeTheFirstSuspension(beforeTheFirstSuspension);
            }, ("fault after a suspension", afterASuspension), ("fault before the first suspension", beforeTheFirstSuspension));

            Assert.That(reports, Is.EqualTo("fault after a suspension: 1, fault before the first suspension: 1"));
        }

        [Test]
        public void AnAsyncMethodFaultReadThroughGetResult_IsNotReported()
        {
            var read = new InvalidOperationException("fault read through GetResult");
            var control = new InvalidOperationException("control: never read");

            var reports = ReportsOf(() =>
            {
                ReadAFault(read);
                DropAFaultAfterASuspension(control);
            }, ("fault read through GetResult", read), ("control", control));

            Assert.That(reports, Is.EqualTo("fault read through GetResult: 0, control: 1"));
        }

        [Test]
        public void AnAsyncMethodCancellationNobodyReads_IsNotReported()
        {
            var canceled = new OperationCanceledException("cancellation, never read");
            var control = new InvalidOperationException("control: never read");

            var reports = ReportsOf(() =>
            {
                DropAFaultAfterASuspension(canceled);
                DropAFaultAfterASuspension(control);
            }, ("cancellation", canceled), ("control", control));

            Assert.That(reports, Is.EqualTo("cancellation: 0, control: 1"));
        }

        [Test]
        public void TheKitsFaultedInputsNobodyAwaits_AreNotReported()
        {
            // An input that a library is right not to await (Or's fallback after a success, X3): the kit
            // completes it through AwaitableCompletionSource, which the double never reports.
            var manual = new InvalidOperationException("ManualAwaitable.SetException, never awaited");
            var manualOfT = new InvalidOperationException("ManualAwaitable<int>.Faulted, never awaited");
            var source = new InvalidOperationException("AwaitableCompletionSource.SetException, never awaited");
            var control = new InvalidOperationException("control: never read");

            var reports = ReportsOf(() =>
            {
                DropTheKitsFaultedInputs(manual, manualOfT, source);
                DropAFaultAfterASuspension(control);
            }, ("ManualAwaitable", manual), ("ManualAwaitable<int>", manualOfT), ("AwaitableCompletionSource", source), ("control", control));

            Assert.That(reports, Is.EqualTo("ManualAwaitable: 0, ManualAwaitable<int>: 0, AwaitableCompletionSource: 0, control: 1"));
        }

        /// <summary>
        /// How many reports of each instance arrive while <paramref name="leak"/> runs and the finalizers run
        /// after it, as "name: count, ...".
        /// </summary>
        private static string ReportsOf(Action leak, params (string Name, Exception Error)[] errors)
        {
            foreach (var error in errors) UnobservedExceptionFixture.Exclude(error.Error);

            var reported = new List<Exception>();
            Action<Exception> record = exception =>
            {
                lock (reported) reported.Add(exception);
            };

            UnobservedAwaitable.UnobservedException += record;
            try
            {
                leak();
                for (var i = 0; i < 2; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
            }
            finally
            {
                UnobservedAwaitable.UnobservedException -= record;
            }

            var counts = new string[errors.Length];
            lock (reported)
            {
                for (var i = 0; i < errors.Length; i++)
                {
                    var count = 0;
                    foreach (var exception in reported)
                        if (ReferenceEquals(exception, errors[i].Error)) count++;
                    counts[i] = errors[i].Name + ": " + count;
                }
            }

            return string.Join(", ", counts);
        }

        // The leaks are in methods of their own, so that no local of the test keeps an Awaitable alive.

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DropAFaultAfterASuspension(Exception error)
        {
            var gate = new AwaitableCompletionSource();
            _ = ThrowsAfter(gate.Awaitable, error);
            gate.SetResult();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DropAFaultBeforeTheFirstSuspension(Exception error)
        {
            _ = ThrowsAfter(null, error);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReadAFault(Exception error)
        {
            var gate = new AwaitableCompletionSource();
            var faulted = ThrowsAfter(gate.Awaitable, error);
            gate.SetResult();
            var thrown = Assert.Throws<InvalidOperationException>(() => faulted.GetAwaiter().GetResult());
            Assert.That(thrown, Is.SameAs(error));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DropTheKitsFaultedInputs(Exception manual, Exception manualOfT, Exception source)
        {
            new ManualAwaitable().SetException(manual);
            _ = ManualAwaitable<int>.Faulted(manualOfT);
            new AwaitableCompletionSource().SetException(source);
        }

        /// <summary>An async method that throws <paramref name="error"/> after awaiting <paramref name="gate"/>, or at once without one.</summary>
        private static async Awaitable ThrowsAfter(Awaitable gate, Exception error)
        {
            if (gate == null) throw error;
            await gate;
            throw error;
        }
    }
}
#endif
