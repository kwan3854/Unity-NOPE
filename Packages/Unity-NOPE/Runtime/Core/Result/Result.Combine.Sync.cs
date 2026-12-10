using System;

#if NOPE_AWAITABLE
// using NOPE.Runtime.Core.Awaitable;
#endif

namespace NOPE.Runtime.Core.Result
{
    public readonly partial struct Result
    {

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<(T1, T2), E> CombineValues<T1, T2, E>(
            Result<T1, E> r1,
            Result<T2, E> r2)
        {
            if (!r1._isSuccess) return new Result<(T1, T2), E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<(T1, T2), E>(default, false, r2._error);
            return new Result<(T1, T2), E>((r1._value, r2._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<(T1, T2, T3), E> CombineValues<T1, T2, T3, E>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3)
        {
            if (!r1._isSuccess) return new Result<(T1, T2, T3), E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<(T1, T2, T3), E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<(T1, T2, T3), E>(default, false, r3._error);
            return new Result<(T1, T2, T3), E>((r1._value, r2._value, r3._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<(T1, T2, T3, T4), E> CombineValues<T1, T2, T3, T4, E>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3,
            Result<T4, E> r4)
        {
            if (!r1._isSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r3._error);
            if (!r4._isSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r4._error);
            return new Result<(T1, T2, T3, T4), E>((r1._value, r2._value, r3._value, r4._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<(T1, T2, T3, T4, T5), E> CombineValues<T1, T2, T3, T4, T5, E>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3,
            Result<T4, E> r4,
            Result<T5, E> r5)
        {
            if (!r1._isSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r3._error);
            if (!r4._isSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r4._error);
            if (!r5._isSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r5._error);
            return new Result<(T1, T2, T3, T4, T5), E>((r1._value, r2._value, r3._value, r4._value, r5._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<T[], E> CombineValues<T, E>(
            params Result<T, E>[] results)
        {
            // Two passes and no LINQ (#100): the first failure wins, then the values are copied in order.
            for (var i = 0; i < results.Length; i++)
            {
                if (!results[i]._isSuccess)
                    return new Result<T[], E>(default, false, results[i]._error);
            }

            if (results.Length == 0)
                return new Result<T[], E>(Array.Empty<T>(), true, default);

            var values = new T[results.Length];
            for (var i = 0; i < results.Length; i++)
            {
                values[i] = results[i]._value;
            }

            return new Result<T[], E>(values, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<Unit, E> Combine<E>(params Result<Unit, E>[] results)
        {
            foreach (var result in results)
            {
                if (!result._isSuccess)
                    return new Result<Unit, E>(default, false, result._error);
            }

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<Unit, E> Combine<E, T1, T2>(
            Result<T1, E> r1,
            Result<T2, E> r2)
        {
            if (!r1._isSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<Unit, E>(default, false, r2._error);
            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<Unit, E> Combine<E, T1, T2, T3>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3)
        {
            if (!r1._isSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<Unit, E>(default, false, r3._error);
            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<Unit, E> Combine<E, T1, T2, T3, T4>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3,
            Result<T4, E> r4)
        {
            if (!r1._isSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<Unit, E>(default, false, r3._error);
            if (!r4._isSuccess) return new Result<Unit, E>(default, false, r4._error);
            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static Result<Unit, E> Combine<E, T1, T2, T3, T4, T5>(
            Result<T1, E> r1,
            Result<T2, E> r2,
            Result<T3, E> r3,
            Result<T4, E> r4,
            Result<T5, E> r5)
        {
            if (!r1._isSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2._isSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3._isSuccess) return new Result<Unit, E>(default, false, r3._error);
            if (!r4._isSuccess) return new Result<Unit, E>(default, false, r4._error);
            if (!r5._isSuccess) return new Result<Unit, E>(default, false, r5._error);
            return new Result<Unit, E>(Unit.Value, true, default);
        }
    }
}
