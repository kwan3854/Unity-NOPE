#nullable enable

using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Splits the maybe into its state and its value, for deconstruction and positional patterns:
        /// <c>var (hasValue, value) = maybe;</c> or <c>if (maybe is (true, var value))</c>, with
        /// <c>using NOPE.Runtime.Core.Maybe;</c>. Never throws; the value of <c>None</c> is <c>default</c>.
        /// </summary>
        // An extension, not a member of Maybe (#90): a member would take over a Deconstruct of the same arity that
        // user code already declares for Maybe, silently with var. An extension in the caller's own namespace keeps
        // binding first, and one imported next to this namespace is CS0121.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Deconstruct<T>(this Maybe<T> maybe, out bool hasValue, out T? value)
        {
            hasValue = maybe._hasValue;
            value = maybe._value;
        }
    }
}
