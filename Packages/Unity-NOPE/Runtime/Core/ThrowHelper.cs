#nullable enable

using System;
using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core
{
    /// <summary>
    /// The exceptions of the checked accessors, thrown out of line: a getter that only calls one of these stays
    /// small enough to inline on Mono and IL2CPP (#98, finding P-1). The messages are part of the contract.
    /// </summary>
    internal static class ThrowHelper
    {
        /// <summary>
        /// The message of the overloads reserved for #105: a state overload with a callback that returns a task, one
        /// per operator whose synchronous state overload (#81) would otherwise take that callback and return the task
        /// as its value or drop it. They are obsolete as errors, so such a call does not compile (CS0619), and #105 can
        /// replace them without silently changing the binding of any call that compiles. Their bodies throw
        /// NotSupportedException with it. The last sentence is for a user's own extension method of the same shape
        /// (a CancellationToken and a callback that returns a task), which these overloads now win in the layouts of
        /// behavior-contract.md, section 10: the same remedies as for a synchronous helper keep it.
        /// </summary>
        internal const string ReservedForIssue105 =
            "Reserved for #105: the state overloads take synchronous callbacks only. " +
            "For a callback that returns a task, use the overload without a state and capture the state in the lambda. " +
            "If the call is meant for an extension method of your own, call it with its own parameter names, " +
            "rename it, or call it as a static method.";

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ValueOfAFailedResult()
        {
            throw new InvalidOperationException("Attempted to access Value of a failed Result.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ErrorOfASuccessfulResult()
        {
            throw new InvalidOperationException("Attempted to access Error of a successful Result.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void NoValueInMaybe()
        {
            throw new InvalidOperationException("No value in Maybe.");
        }
    }
}
