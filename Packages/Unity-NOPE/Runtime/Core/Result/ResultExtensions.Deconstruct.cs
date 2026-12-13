#nullable enable

using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Splits the result into its state, its value and its error, for deconstruction and positional patterns:
        /// <c>var (isSuccess, value, error) = result;</c> or <c>case (false, _, var error):</c>, with
        /// <c>using NOPE.Runtime.Core.Result;</c>. Never throws; the side that is absent is <c>default</c>.
        /// </summary>
        // An extension, not a member of Result (#90): a member would take over a Deconstruct of the same arity that
        // user code already declares for Result, silently with var. An extension in the caller's own namespace keeps
        // binding first, and one imported next to this namespace is CS0121.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Deconstruct<T, E>(this Result<T, E> result, out bool isSuccess, out T? value, out E? error)
        {
            isSuccess = result.IsSuccess;
            value = result._value;
            error = result._error;
        }
    }
}
