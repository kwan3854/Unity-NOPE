using System;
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
}
