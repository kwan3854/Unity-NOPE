using System;
using System.Runtime.CompilerServices;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;

namespace NOPE.R3
{
    /// <summary>
    /// Conversions from <see cref="global::R3.Result"/> (R3 stream completion result) to
    /// <see cref="Result{T, TError}"/>.
    /// </summary>
    public static class R3ResultExtensions
    {
        /// <summary>
        /// Converts an R3 completion result into a NOPE <see cref="Result{T, TError}"/>:
        /// success becomes <see cref="Unit.Value"/> and failure keeps the underlying exception.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<Unit, Exception> ToNopeResult(this global::R3.Result result)
        {
            return result.IsSuccess
                ? Result<Unit, Exception>.Success(Unit.Value)
                : Result<Unit, Exception>.Failure(result.Exception);
        }
    }
}
