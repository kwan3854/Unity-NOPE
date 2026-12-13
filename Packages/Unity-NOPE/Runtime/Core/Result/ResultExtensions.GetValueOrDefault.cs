#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Returns the value of a successful Result, or defaultValue when it failed. The error is discarded.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [return: NotNullIfNotNull("defaultValue")]
        public static T? GetValueOrDefault<T, E>(
            this Result<T, E> result,
            T? defaultValue = default)
        {
            return result.IsSuccess ? result._value : defaultValue;
        }
    }
}
