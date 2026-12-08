using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
using NOPE.AwaitableDouble;
#endif

// No namespace on purpose: a [SetUpFixture] outside every namespace applies to every test of the
// assembly, the legacy tests included.

/// <summary>
/// Gate 9 of docs/testing/test-architecture.md (#54): fails the run when a task fault, or a UniTask
/// cancellation, was reported as unobserved while the tests ran.
///
/// Reports arrive from the finalizer thread when the garbage collector finalizes a faulted task that
/// nobody awaited. So the fixture forces two collections at the start (anything left over from before
/// the run is discarded) and two at the end, waits for the finalizers, and fails if anything was
/// reported in between. Which test leaked cannot be known (finalization order); the message carries
/// the exception with its stack trace, which names the code that threw.
///
/// UniTask settings for the duration of the run, restored at the end:
///   PropagateOperationCanceledException = true  (by default UniTask drops unobserved cancellations)
///   DispatchUnityMainThread = false              (Unity only: by default a report is posted to the
///                                                 main thread and arrives frames after this check)
/// UniTask reports a cancellation only when a task is forgotten (Forget, async UniTaskVoid) or a
/// pooled source is reused; a canceled task that is simply dropped is reported by no runtime.
///
/// What the gate does not see (docs/testing/README.md, gate 9):
///   - A faulted Awaitable in Unity: UnityEngine.Awaitable reports nothing when an async method faults
///     and nobody awaits it. On .NET the Awaitable double does (NOPE.AwaitableDouble.UnobservedAwaitable,
///     faults of async methods only), so in the Awaitable flavor the gate works on .NET only.
///   - A canceled UniTask or Awaitable that is dropped without Forget (above).
///   - A faulted task the kit made and never completed for a library to await (ManualUniTask,
///     ManualAwaitable): only an AwaitCount assertion notices an input that was wrongly skipped.
///   - A fault that happens after this teardown (a real delay that outlives the run), and a faulted
///     Task or Awaitable that is still referenced at the teardown (it is not collected, so not finalized).
///
/// A report is only stored on the finalizer thread. The teardown formats the first ShownReports of them
/// and counts the rest, so that a mass leak fails the run quickly instead of formatting thousands of
/// stack traces. The self-tests of a report channel leak on purpose; <see cref="Exclude"/> leaves out
/// exactly the exception instances they count themselves.
/// </summary>
[SetUpFixture]
public sealed class UnobservedExceptionFixture
{
    private const int ShownReports = 20;

    private static readonly object Gate = new object();
    private static readonly List<KeyValuePair<string, Exception>> Reports = new List<KeyValuePair<string, Exception>>();
    private static readonly HashSet<Exception> Excluded = new HashSet<Exception>();

#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
    private bool _propagateCancellation;
#if UNITY_2018_3_OR_NEWER
    private bool _dispatchToMainThread;
#endif
#endif

    /// <summary>
    /// Leaves this exception instance out of the gate, for a self-test that leaks it on purpose to check
    /// that a report channel reports it (AwaitableDoubleReportTests). Only the instance is left out: any
    /// other leak of the run, the same test's included, is still counted.
    /// </summary>
    public static void Exclude(Exception exception)
    {
        lock (Gate) Excluded.Add(exception);
    }

    [OneTimeSetUp]
    public void Subscribe()
    {
        TaskScheduler.UnobservedTaskException += OnTaskException;
#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
        _propagateCancellation = UniTaskScheduler.PropagateOperationCanceledException;
        UniTaskScheduler.PropagateOperationCanceledException = true;
#if UNITY_2018_3_OR_NEWER
        _dispatchToMainThread = UniTaskScheduler.DispatchUnityMainThread;
        UniTaskScheduler.DispatchUnityMainThread = false;
#endif
        UniTaskScheduler.UnobservedTaskException += OnUniTaskException;
#endif
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
        UnobservedAwaitable.UnobservedException += OnAwaitableException;
#endif

        // Whatever was left unobserved before the run (another assembly, the editor) is not this run's.
        Settle();
        int discarded;
        lock (Gate)
        {
            discarded = Reports.Count;
            Reports.Clear();
        }

        if (discarded > 0) Say("UnobservedExceptionFixture: " + discarded + " report(s) from before the run discarded.");
    }

    [OneTimeTearDown]
    public void Check()
    {
        try
        {
            Settle();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnTaskException;
#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
            UniTaskScheduler.UnobservedTaskException -= OnUniTaskException;
            UniTaskScheduler.PropagateOperationCanceledException = _propagateCancellation;
#if UNITY_2018_3_OR_NEWER
            UniTaskScheduler.DispatchUnityMainThread = _dispatchToMainThread;
#endif
#endif
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
            UnobservedAwaitable.UnobservedException -= OnAwaitableException;
#endif
        }

        KeyValuePair<string, Exception>[] reports;
        lock (Gate)
        {
            reports = Reports.ToArray();
            Reports.Clear();
        }

        Say("UnobservedExceptionFixture: " + reports.Length + " unobserved exception(s) reported during the run.");
        if (reports.Length > 0)
        {
            var message = new System.Text.StringBuilder();
            message.Append(reports.Length).Append(" unobserved exception(s) reported during the run (gate 9, #54):");
            for (var i = 0; i < reports.Length && i < ShownReports; i++)
                message.Append(Environment.NewLine).Append(Format(reports[i].Key, reports[i].Value));
            if (reports.Length > ShownReports)
                message.Append(Environment.NewLine).Append("  ... and ").Append(reports.Length - ShownReports).Append(" more");
            Assert.Fail(message.ToString());
        }
    }

    /// <summary>
    /// The count is the evidence of the gate, so it goes everywhere a runner keeps it: the console of
    /// dotnet test (Progress), the output of this suite in the NUnit XML (Out), and the editor or
    /// player log (Debug.Log; the Unity runner drops Progress).
    /// </summary>
    private static void Say(string line)
    {
        TestContext.Progress.WriteLine(line);
        TestContext.Out.WriteLine(line);
#if UNITY_5_3_OR_NEWER
        UnityEngine.Debug.Log(line);
#endif
    }

    private static void Settle()
    {
        for (var i = 0; i < 2; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    private static void OnTaskException(object sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        Record("TaskScheduler", e.Exception);
    }

#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
    private static void OnUniTaskException(Exception exception)
    {
        Record("UniTaskScheduler", exception);
    }
#endif

#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
    private static void OnAwaitableException(Exception exception)
    {
        Record("UnobservedAwaitable (double)", exception);
    }

#endif
    /// <summary>Runs on the finalizer thread, so it only stores the report (see the class comment).</summary>
    private static void Record(string channel, Exception exception)
    {
        lock (Gate)
        {
            if (exception != null && Excluded.Contains(exception)) return;
            Reports.Add(new KeyValuePair<string, Exception>(channel, exception));
        }
    }

    private static string Format(string channel, Exception exception)
    {
        var text = exception == null ? "(null)" : exception.ToString();
        var lines = text.Split('\n');
        if (lines.Length > 8) text = string.Join("\n", lines, 0, 8) + "\n   ...";
        return "  [" + channel + "] " + text.Replace("\n", "\n    ");
    }
}
