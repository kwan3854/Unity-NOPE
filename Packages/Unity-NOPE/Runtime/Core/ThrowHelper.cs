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
