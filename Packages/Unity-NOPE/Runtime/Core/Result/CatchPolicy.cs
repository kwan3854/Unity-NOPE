#nullable enable

using System;

namespace NOPE.Runtime.Core.Result
{
    /// <summary>
    /// What <c>Result.Of</c>, <c>MapSafe</c>, <c>BindSafe</c> and <c>TapSafe</c> do with an
    /// <see cref="OperationCanceledException"/> of their callback (#106). It is the last argument of the overloads
    /// that take one: <c>Result.Of(() =&gt; LoadAsync(id, token), ex =&gt; new LoadError(ex), CatchPolicy.PropagateCancellation)</c>.
    /// The overloads without it behave as with <see cref="IncludeCancellation"/>.
    /// </summary>
    public enum CatchPolicy
    {
        /// <summary>
        /// A cancellation is an exception like any other: it goes to the error handler and comes back as a failure.
        /// This is what the overloads without a policy do, and what any value other than
        /// <see cref="PropagateCancellation"/> does.
        /// </summary>
        IncludeCancellation = 0,

        /// <summary>
        /// A cancellation stays a cancellation: an <see cref="OperationCanceledException"/> that the callback throws,
        /// or that the task it returns ends with, is not handed to the error handler. A synchronous overload rethrows
        /// it; an asynchronous overload returns a canceled task. Every other exception goes to the error handler as
        /// before. Use it for work tied to a token such as <c>destroyCancellationToken</c>, so that the rest of the
        /// chain does not run on a result that exists only because the work was canceled.
        /// </summary>
        PropagateCancellation = 1,
    }

    /// <summary>The one decision of a <see cref="CatchPolicy"/>, for the overloads that take one.</summary>
    internal static class CatchPolicies
    {
        /// <summary>
        /// Whether <paramref name="exception"/> leaves the call under <paramref name="policy"/> instead of going to
        /// the error handler. A caller rethrows it from its <c>catch</c> with <c>throw;</c>, which keeps the instance
        /// and its stack trace.
        /// </summary>
        internal static bool Propagates(this CatchPolicy policy, Exception exception)
        {
            return policy == CatchPolicy.PropagateCancellation && exception is OperationCanceledException;
        }
    }
}
