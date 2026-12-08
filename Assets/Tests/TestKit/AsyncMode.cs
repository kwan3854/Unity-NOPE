namespace NOPE.TestKit
{
    /// <summary>How an asynchronous input (a receiver task, an input task or the task of a callback) behaves.</summary>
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

        /// <summary>Callbacks only: the callback throws before it returns (for an asynchronous callback: before it returns its task).</summary>
        SyncThrow,

        /// <summary>Callbacks only: the callback throws an OperationCanceledException before it returns.</summary>
        SyncCancel,
    }

    public static class AsyncModes
    {
        /// <summary>The states of a task that is handed to the code under test.</summary>
        public static readonly AsyncMode[] ForTasks =
        {
            AsyncMode.CompletedValue, AsyncMode.PendingValue,
            AsyncMode.CompletedFault, AsyncMode.PendingFault,
            AsyncMode.CompletedCancel, AsyncMode.PendingCancel,
        };

        /// <summary>The behaviors of an asynchronous callback: the six task states, and a throw before the task exists.</summary>
        public static readonly AsyncMode[] ForAsyncCallbacks =
        {
            AsyncMode.CompletedValue, AsyncMode.PendingValue,
            AsyncMode.CompletedFault, AsyncMode.PendingFault,
            AsyncMode.CompletedCancel, AsyncMode.PendingCancel,
            AsyncMode.SyncThrow, AsyncMode.SyncCancel,
        };

        /// <summary>A synchronous callback returns, throws, or throws an OperationCanceledException.</summary>
        public static readonly AsyncMode[] ForSyncCallbacks =
        {
            AsyncMode.CompletedValue, AsyncMode.SyncThrow, AsyncMode.SyncCancel,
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
            return mode == AsyncMode.CompletedCancel || mode == AsyncMode.PendingCancel || mode == AsyncMode.SyncCancel;
        }

        /// <summary>True when the callback throws before a task exists.</summary>
        public static bool ThrowsBeforeReturning(AsyncMode mode)
        {
            return mode == AsyncMode.SyncThrow || mode == AsyncMode.SyncCancel;
        }
    }
}
