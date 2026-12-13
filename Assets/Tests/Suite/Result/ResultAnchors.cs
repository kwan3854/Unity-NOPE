using System;
using System.Collections.Generic;
using System.Threading;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Inputs of the synchronous anchor tests of the Result families (docs/testing/behavior-contract.md,
    /// sections 3 to 5). The value and the error are not default values, so a method that passes
    /// default(T) or default(E) instead of the payload is visible.
    /// </summary>
    internal static class ResultAnchors
    {
        /// <summary>The value of <see cref="Ok"/>.</summary>
        public const int Value = 3;

        /// <summary>The error of <see cref="Err"/>.</summary>
        public const string Error = "e1";

        public static readonly Result<int, string> Ok = Result<int, string>.Success(Value);

        public static readonly Result<int, string> Err = Result<int, string>.Failure(Error);

        /// <summary>
        /// The receivers of the asynchronous matrices: a success, a failure with an error that is not the default,
        /// and default(Result), a failure whose error is null.
        /// </summary>
        public static readonly Result<int, string>[] AsyncReceivers = { Ok, Err, default };

        private static readonly List<Exception> Named = new List<Exception>();

        /// <summary>
        /// The error handler of the asynchronous matrices of the Safe family. It names a cancellation by its token
        /// only: the UniTask flavor does not keep the instance of an OperationCanceledException, nor a derived type
        /// (contract X7, #78), and the matrix compares cancellations by token. Any other exception is named by its
        /// instance, so a replaced or wrapped exception gives a different error than the synchronous reference.
        /// </summary>
        public static readonly Func<Exception, string> ErrorOf = exception =>
        {
            if (exception is OperationCanceledException canceled) return "handled cancellation, " + Describe.Token(canceled.CancellationToken);
            var index = Named.FindIndex(known => ReferenceEquals(known, exception));
            if (index < 0)
            {
                Named.Add(exception);
                index = Named.Count - 1;
            }

            return "handled " + Describe.Exception(exception) + " #" + index;
        };

        /// <summary>The words of a case name that say how its callback fails (#99).</summary>
        public static string FailureText(CallbackFailure failure)
        {
            switch (failure)
            {
                case CallbackFailure.Throws: return "that throws";
                case CallbackFailure.ThrowsBeforeItsTask: return "that throws before it returns its task";
                case CallbackFailure.CompletedTaskFails: return "whose completed task fails";
                default: return "whose pending task fails";
            }
        }

        /// <summary>Runs a synchronous call and returns what it returned or threw.</summary>
        public static Outcome<T> Run<T>(Func<T> call) => Outcome<T>.Capture(call);

        /// <summary>
        /// The method of the UniTask overloads of MapSafe and BindSafe that hands the handler the exception of an async callback
        /// that failed before anything was pending. Before #286 it captured and rethrew every such exception on the way.
        /// </summary>
        public const string UniTaskRethrowSite = "FailedBeforeSuspension";

        /// <summary>
        /// The async method in which the Awaitable overloads of MapSafe and BindSafe await the Awaitable of an async callback.
        /// Before #286 they called the callback inside it, so its method builder captured an exception that the callback threw
        /// before it returned its Awaitable, and the overload rethrew it.
        /// </summary>
        public const string AwaitableRethrowSite = "AwaitWhereStarted";

        /// <summary>
        /// How many lines of the stack trace of <paramref name="exception"/> name <paramref name="method"/>. A capture and rethrow
        /// (ExceptionDispatchInfo) adds the frames of the rethrow to the trace, on CoreCLR, Mono and IL2CPP alike, so a method
        /// that rethrows the exception it was already in appears once more (#286).
        /// </summary>
        public static int FramesNaming(Exception exception, string method)
        {
            var count = 0;
            foreach (var line in (exception.StackTrace ?? "").Split('\n'))
            {
                if (line.Contains(method)) count++;
            }

            return count;
        }

        /// <summary>
        /// The trace of these events, in this order. Arguments compare as the suite compares values:
        /// an exception by reference, so a trace built with the thrown instance asserts that the
        /// callback received that very instance.
        /// </summary>
        public static Trace TraceOf(params (string Name, object Argument)[] events)
        {
            var trace = new Trace();
            foreach (var e in events) trace.Add(e.Name, e.Argument);
            return trace;
        }
    }

    /// <summary>The OperationCanceledException of the X7 tests: a derived type with a message of its own.</summary>
    internal sealed class CallbackCanceledException : OperationCanceledException
    {
        public CallbackCanceledException(CancellationToken token)
            : base("canceled by the callback", token)
        {
        }
    }

    /// <summary>How the callback of a MapSafe or BindSafe case fails (#99).</summary>
    internal enum CallbackFailure
    {
        /// <summary>A synchronous callback throws.</summary>
        Throws,

        /// <summary>An asynchronous callback throws before it returns its task.</summary>
        ThrowsBeforeItsTask,

        /// <summary>An asynchronous callback returns a task that has already failed.</summary>
        CompletedTaskFails,

        /// <summary>An asynchronous callback returns a pending task, which fails when the case releases it.</summary>
        PendingTaskFails,
    }

    /// <summary>
    /// One way through an asynchronous overload of MapSafe or BindSafe whose callback fails (#99): the overload, whether its
    /// receiver task is still pending when the call is made, how the callback fails, and the call, which takes the handler.
    /// <see cref="Release"/> completes the pending inputs in order, the receiver first; it is null when every input is
    /// completed. A case creates its own sources and is used once.
    /// </summary>
    internal sealed class SafeCase<TTask>
    {
        public SafeCase(string name, bool receiverPending, CallbackFailure failure, Func<Func<Exception, string>, TTask> call, Action release)
        {
            Name = name;
            ReceiverPending = receiverPending;
            Failure = failure;
            Call = call;
            Release = release;
        }

        public string Name { get; }

        public bool ReceiverPending { get; }

        public CallbackFailure Failure { get; }

        public Func<Func<Exception, string>, TTask> Call { get; }

        public Action Release { get; }

        /// <summary>The callback's task is pending when the method awaits it.</summary>
        public bool CallbackPending => Failure == CallbackFailure.PendingTaskFails;

        /// <summary>The callback is a task-returning one (the overload awaits what it returns).</summary>
        public bool CallbackIsAsync => Failure != CallbackFailure.Throws;
    }
}
