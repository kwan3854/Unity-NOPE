using System;
using System.Runtime.CompilerServices;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;

namespace NOPE.R3
{
    /// <summary>
    /// Conversions between <see cref="global::R3.Result"/> (R3 stream completion result) and
    /// <see cref="Result{T, E}"/>.
    /// </summary>
    public static class R3ResultExtensions
    {
        /// <summary>
        /// Converts an R3 completion result into a NOPE <see cref="Result{T, E}"/>:
        /// success becomes <see cref="Unit.Value"/> and failure keeps the underlying exception.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<Unit, Exception> ToNopeResult(this global::R3.Result result)
        {
            return result.IsSuccess
                ? Result<Unit, Exception>.Success(Unit.Value)
                : Result<Unit, Exception>.Failure(result.Exception);
        }

        /// <summary>
        /// Converts a NOPE <see cref="Result{T, E}"/> whose error type is <see cref="Exception"/>
        /// into an R3 completion result. Throws <see cref="ArgumentNullException"/> if the result
        /// is a failure whose error is <see langword="null"/>, matching <see cref="global::R3.Result.Failure(Exception)"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static global::R3.Result ToR3Result<T>(this Result<T, Exception> result)
        {
            if (result.IsSuccess)
            {
                return global::R3.Result.Success;
            }

            result.TryGetError(out var error);
            return global::R3.Result.Failure(error);
        }
    }
}
