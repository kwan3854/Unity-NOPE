using System;
using System.Collections.Generic;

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
            if (!r1.IsSuccess) return new Result<(T1, T2), E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<(T1, T2), E>(default, false, r2._error);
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
            if (!r1.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, r3._error);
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
            if (!r1.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r3._error);
            if (!r4.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, r4._error);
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
            if (!r1.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r3._error);
            if (!r4.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r4._error);
            if (!r5.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, r5._error);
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
                if (!results[i].IsSuccess)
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
        /// Combines a list of Results into a single Result that holds their values in order. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// Takes a <see cref="List{T}"/> or any other <see cref="IReadOnlyList{T}"/> without <c>ToArray()</c> (#103). An
        /// array still binds to the <c>params</c> overload. An empty list gives an empty array.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown if the list is null.</exception>
        public static Result<T[], E> CombineValues<T, E>(
            IReadOnlyList<Result<T, E>> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));

            // As the params overload (#100): the first failure wins, then the values are copied in order.
            var count = results.Count;
            for (var i = 0; i < count; i++)
            {
                var result = results[i];
                if (!result.IsSuccess)
                    return new Result<T[], E>(default, false, result._error);
            }

            if (count == 0)
                return new Result<T[], E>(Array.Empty<T>(), true, default);

            var values = new T[count];
            for (var i = 0; i < count; i++)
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
                if (!result.IsSuccess)
                    return new Result<Unit, E>(default, false, result._error);
            }

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines a list of Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// Takes a <see cref="List{T}"/> or any other <see cref="IReadOnlyList{T}"/> without <c>ToArray()</c> (#103), of
        /// Results of any value type; the values are not kept. An array of <c>Result&lt;Unit, E&gt;</c> still binds to the
        /// <c>params</c> overload. An empty list is a success.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown if the list is null.</exception>
        public static Result<Unit, E> Combine<T, E>(
            IReadOnlyList<Result<T, E>> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));

            var count = results.Count;
            for (var i = 0; i < count; i++)
            {
                var result = results[i];
                if (!result.IsSuccess)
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
            if (!r1.IsSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<Unit, E>(default, false, r2._error);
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
            if (!r1.IsSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<Unit, E>(default, false, r3._error);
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
            if (!r1.IsSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<Unit, E>(default, false, r3._error);
            if (!r4.IsSuccess) return new Result<Unit, E>(default, false, r4._error);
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
            if (!r1.IsSuccess) return new Result<Unit, E>(default, false, r1._error);
            if (!r2.IsSuccess) return new Result<Unit, E>(default, false, r2._error);
            if (!r3.IsSuccess) return new Result<Unit, E>(default, false, r3._error);
            if (!r4.IsSuccess) return new Result<Unit, E>(default, false, r4._error);
            if (!r5.IsSuccess) return new Result<Unit, E>(default, false, r5._error);
            return new Result<Unit, E>(Unit.Value, true, default);
        }
    }
}
