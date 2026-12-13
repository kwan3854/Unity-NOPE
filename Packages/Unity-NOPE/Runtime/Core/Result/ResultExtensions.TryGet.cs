#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Tries to get the value from a <see cref="Result{T, E}"/>.
        /// </summary>
        /// <returns>True if the Result is successful, false otherwise.</returns>
        public static bool TryGetValue<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out T value)
        {
            value = default;
            if (!result.IsSuccess) return false;
            value = result._value;
            return true;
        }

        /// <summary>
        /// Tries to get the error from a <see cref="Result{T, E}"/>.
        /// </summary>
        /// <returns>True if the Result is failed, false otherwise.</returns>
        public static bool TryGetError<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out E error)
        {
            error = default;
            if (result.IsSuccess) return false;
            error = result._error;
            return true;
        }
    }
}
