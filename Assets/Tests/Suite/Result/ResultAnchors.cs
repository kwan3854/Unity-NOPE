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

        /// <summary>Runs a synchronous call and returns what it returned or threw.</summary>
        public static Outcome<T> Run<T>(Func<T> call) => Outcome<T>.Capture(call);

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
}
