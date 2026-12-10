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
        /// Names the error, as <c>Failure(...)</c> prints it (#90). The caller boxes the error inside its failing branch
        /// only, and the text is built here, so the success path pays nothing. If the error's own <c>ToString()</c>
        /// throws, the message is the one of 1.6.0: reading <c>Value</c> of a failure always throws this exception type.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ValueOfAFailedResult(object error)
        {
            const string message = "Attempted to access Value of a failed Result.";
            string text;
            try
            {
                text = message + " Error: " + Display.Of(error);
            }
            catch (Exception)
            {
                text = message;
            }

            throw new InvalidOperationException(text);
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
