using System;
using System.Collections.Generic;

namespace NOPE.TestKit
{
    /// <summary>How an asynchronous input (a source task or a callback's task) behaves.</summary>
    public enum AsyncMode
    {
        /// <summary>Already completed with a value when handed over.</summary>
        CompletedValue,
        /// <summary>Pending when handed over; completed with a value later by the test.</summary>
        PendingValue,
        /// <summary>Already faulted when handed over.</summary>
        CompletedFault,
        /// <summary>Pending when handed over; faulted later by the test.</summary>
        PendingFault,
        /// <summary>Already canceled when handed over.</summary>
        CompletedCancel,
        /// <summary>Pending when handed over; canceled later by the test.</summary>
        PendingCancel,
        /// <summary>Callbacks only: the callback throws before returning a task.</summary>
        SyncThrow,
    }

    public static class AsyncModes
    {
        public static readonly AsyncMode[] ForSources =
        {
            AsyncMode.CompletedValue, AsyncMode.PendingValue,
            AsyncMode.CompletedFault, AsyncMode.PendingFault,
            AsyncMode.CompletedCancel, AsyncMode.PendingCancel,
        };

        public static readonly AsyncMode[] ForCallbacks =
        {
            AsyncMode.CompletedValue, AsyncMode.PendingValue,
            AsyncMode.CompletedFault, AsyncMode.PendingFault,
            AsyncMode.CompletedCancel, AsyncMode.PendingCancel,
            AsyncMode.SyncThrow,
        };

        /// <summary>Sync callbacks either return or throw; a cancel is a thrown OperationCanceledException.</summary>
        public static readonly AsyncMode[] ForSyncCallbacks =
        {
            AsyncMode.CompletedValue, AsyncMode.SyncThrow, AsyncMode.CompletedCancel,
        };

        public static bool IsPending(AsyncMode mode)
        {
            return mode == AsyncMode.PendingValue || mode == AsyncMode.PendingFault || mode == AsyncMode.PendingCancel;
        }

        public static bool IsValue(AsyncMode mode)
        {
            return mode == AsyncMode.CompletedValue || mode == AsyncMode.PendingValue;
        }

        public static bool IsCancel(AsyncMode mode)
        {
            return mode == AsyncMode.CompletedCancel || mode == AsyncMode.PendingCancel;
        }
    }

    /// <summary>Collects every failing case of a matrix test, so one run reports all of them.</summary>
    public sealed class Failures
    {
        private readonly List<string> _messages = new List<string>();

        public int Checked { get; private set; }

        public void Case() => Checked++;

        public void Add(string caseName, string message)
        {
            _messages.Add(caseName + ": " + message);
        }

        public void AssertNone(string what)
        {
            if (_messages.Count == 0) return;
            throw new NUnit.Framework.AssertionException(
                what + ": " + _messages.Count + " of " + Checked + " cases failed" + Environment.NewLine +
                string.Join(Environment.NewLine, _messages.ToArray()));
        }
    }
}
