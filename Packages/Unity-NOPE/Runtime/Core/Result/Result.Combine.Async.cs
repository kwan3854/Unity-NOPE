#nullable enable

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/Result.Combine.Async.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/Result.Combine.Async.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public readonly partial struct Result
    {
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/Result.Combine.Async.template#Combine
        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<T[], E>> CombineValues<T, E>(
            params UniTask<Result<T, E>>[] results)
        {
            var values = new T[results.Length];
            for (int i = 0; i < results.Length; i++)
            {
                var rr = await results[i];
                if (!rr.IsSuccess)
                    return new Result<T[], E>(default, false, rr._error);
                values[i] = rr._value;
            }
            return new Result<T[], E>(values, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<(T1, T2), E>> CombineValues<T1, T2, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2), E>(default, false, rr2._error);

            return new Result<(T1, T2), E>((rr1._value, rr2._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<(T1, T2, T3), E>> CombineValues<T1, T2, T3, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr3._error);

            return new Result<(T1, T2, T3), E>((rr1._value, rr2._value, rr3._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<(T1, T2, T3, T4), E>> CombineValues<T1, T2, T3, T4, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr4._error);

            return new Result<(T1, T2, T3, T4), E>((rr1._value, rr2._value, rr3._value, rr4._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<(T1, T2, T3, T4, T5), E>> CombineValues<T1, T2, T3, T4, T5, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4,
            UniTask<Result<T5, E>> r5)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr4._error);

            var rr5 = await r5;
            if (!rr5.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr5._error);

            return new Result<(T1, T2, T3, T4, T5), E>((rr1._value, rr2._value, rr3._value, rr4._value, rr5._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<Unit, E>> Combine<E>(
            params UniTask<Result<Unit, E>>[] results)
        {
            for (int i = 0; i < results.Length; i++)
            {
                var rr = await results[i];
                if (!rr.IsSuccess)
                    return new Result<Unit, E>(default, false, rr._error);
            }
            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3, T4>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<Unit, E>(default, false, rr4._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3, T4, T5>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4,
            UniTask<Result<T5, E>> r5)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<Unit, E>(default, false, rr4._error);

            var rr5 = await r5;
            if (!rr5.IsSuccess) return new Result<Unit, E>(default, false, rr5._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/Result.Combine.Async.template#Combine
        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<T[], E>> CombineValues<T, E>(
            params Awaitable<Result<T, E>>[] results)
        {
            var values = new T[results.Length];
            for (int i = 0; i < results.Length; i++)
            {
                var rr = await results[i];
                if (!rr.IsSuccess)
                    return new Result<T[], E>(default, false, rr._error);
                values[i] = rr._value;
            }
            return new Result<T[], E>(values, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<(T1, T2), E>> CombineValues<T1, T2, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2), E>(default, false, rr2._error);

            return new Result<(T1, T2), E>((rr1._value, rr2._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<(T1, T2, T3), E>> CombineValues<T1, T2, T3, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3), E>(default, false, rr3._error);

            return new Result<(T1, T2, T3), E>((rr1._value, rr2._value, rr3._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<(T1, T2, T3, T4), E>> CombineValues<T1, T2, T3, T4, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<(T1, T2, T3, T4), E>(default, false, rr4._error);

            return new Result<(T1, T2, T3, T4), E>((rr1._value, rr2._value, rr3._value, rr4._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<(T1, T2, T3, T4, T5), E>> CombineValues<T1, T2, T3, T4, T5, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4,
            Awaitable<Result<T5, E>> r5)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr4._error);

            var rr5 = await r5;
            if (!rr5.IsSuccess) return new Result<(T1, T2, T3, T4, T5), E>(default, false, rr5._error);

            return new Result<(T1, T2, T3, T4, T5), E>((rr1._value, rr2._value, rr3._value, rr4._value, rr5._value), true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<Unit, E>> Combine<E>(
            params Awaitable<Result<Unit, E>>[] results)
        {
            for (int i = 0; i < results.Length; i++)
            {
                var rr = await results[i];
                if (!rr.IsSuccess)
                    return new Result<Unit, E>(default, false, rr._error);
            }
            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3, T4>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<Unit, E>(default, false, rr4._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3, T4, T5>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4,
            Awaitable<Result<T5, E>> r5)
        {
            var rr1 = await r1;
            if (!rr1.IsSuccess) return new Result<Unit, E>(default, false, rr1._error);

            var rr2 = await r2;
            if (!rr2.IsSuccess) return new Result<Unit, E>(default, false, rr2._error);

            var rr3 = await r3;
            if (!rr3.IsSuccess) return new Result<Unit, E>(default, false, rr3._error);

            var rr4 = await r4;
            if (!rr4.IsSuccess) return new Result<Unit, E>(default, false, rr4._error);

            var rr5 = await r5;
            if (!rr5.IsSuccess) return new Result<Unit, E>(default, false, rr5._error);

            return new Result<Unit, E>(Unit.Value, true, default);
        }
#endif
    }
}
