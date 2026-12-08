#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public readonly partial struct Result
    {
#if NOPE_UNITASK
        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<T[], E>> CombineValues<T, E>(
            params UniTask<Result<T, E>>[] results)
        {
            var values = new T[results.Length];
            var next = 0; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                for (; next < results.Length; next++)
                {
                    var r = await results[next];
                    if (r.IsFailure)
                        return r.Error;
                    values[next] = r.Value;
                }
                return values;
            }
            finally
            {
                for (var i = next + 1; i < results.Length; i++)
                    DroppedTask.Observe(results[i]);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<(T1, T2), E>> CombineValues<T1, T2, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                return (rr1.Value, rr2.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<(T1, T2, T3), E>> CombineValues<T1, T2, T3, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                return (rr1.Value, rr2.Value, rr3.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<(T1, T2, T3, T4), E>> CombineValues<T1, T2, T3, T4, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                return (rr1.Value, rr2.Value, rr3.Value, rr4.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<(T1, T2, T3, T4, T5), E>> CombineValues<T1, T2, T3, T4, T5, E>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4,
            UniTask<Result<T5, E>> r5)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                next = 5;
                var rr5 = await r5;
                if (rr5.IsFailure) return rr5.Error;

                return (rr1.Value, rr2.Value, rr3.Value, rr4.Value, rr5.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
                if (next < 5) DroppedTask.Observe(r5);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<Unit, E>> Combine<E>(
            params UniTask<Result<Unit, E>>[] results)
        {
            var count = results.Length;
            var next = 0; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                for (; next < count; next++)
                {
                    var rr = await results[next];
                    if (rr.IsFailure)
                        return rr.Error;
                }
                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                for (var i = next + 1; i < count; i++)
                    DroppedTask.Observe(results[i]);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3, T4>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async UniTask<Result<Unit, E>> Combine<E, T1, T2, T3, T4, T5>(
            UniTask<Result<T1, E>> r1,
            UniTask<Result<T2, E>> r2,
            UniTask<Result<T3, E>> r3,
            UniTask<Result<T4, E>> r4,
            UniTask<Result<T5, E>> r5)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                next = 5;
                var rr5 = await r5;
                if (rr5.IsFailure) return rr5.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
                if (next < 5) DroppedTask.Observe(r5);
            }
        }
#endif // NOPE_UNITASK

#if NOPE_AWAITABLE 
        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<T[], E>> CombineValues<T, E>(
            params Awaitable<Result<T, E>>[] results)
        {
            var values = new T[results.Length];
            var next = 0; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                for (; next < results.Length; next++)
                {
                    var rr = await results[next];
                    if (rr.IsFailure)
                        return rr.Error;
                    values[next] = rr.Value;
                }
                return values;
            }
            finally
            {
                for (var i = next + 1; i < results.Length; i++)
                    DroppedTask.Observe(results[i]);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<(T1, T2), E>> CombineValues<T1, T2, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                return (rr1.Value, rr2.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<(T1, T2, T3), E>> CombineValues<T1, T2, T3, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                return (rr1.Value, rr2.Value, rr3.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<(T1, T2, T3, T4), E>> CombineValues<T1, T2, T3, T4, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                return (rr1.Value, rr2.Value, rr3.Value, rr4.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<(T1, T2, T3, T4, T5), E>> CombineValues<T1, T2, T3, T4, T5, E>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4,
            Awaitable<Result<T5, E>> r5)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                next = 5;
                var rr5 = await r5;
                if (rr5.IsFailure) return rr5.Error;

                return (rr1.Value, rr2.Value, rr3.Value, rr4.Value, rr5.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
                if (next < 5) DroppedTask.Observe(r5);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<Unit, E>> Combine<E>(
            params Awaitable<Result<Unit, E>>[] results)
        {
            var count = results.Length;
            var next = 0; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                for (; next < count; next++)
                {
                    var rr = await results[next];
                    if (rr.IsFailure)
                        return rr.Error;
                }
                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                for (var i = next + 1; i < count; i++)
                    DroppedTask.Observe(results[i]);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3, T4>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
            }
        }

        /// <summary>
        /// Combines multiple Results into a single Unit Result. If any of the input Results are failures, the first failure is returned.
        /// </summary>
        /// <remarks>
        /// The inputs are awaited one after another in argument order, up to the first failure. The inputs after a failure,
        /// a fault or a cancellation are not awaited; they are observed instead (#60), without delaying the result.
        /// </remarks>
        public static async Awaitable<Result<Unit, E>> Combine<E, T1, T2, T3, T4, T5>(
            Awaitable<Result<T1, E>> r1,
            Awaitable<Result<T2, E>> r2,
            Awaitable<Result<T3, E>> r3,
            Awaitable<Result<T4, E>> r4,
            Awaitable<Result<T5, E>> r5)
        {
            var next = 1; // index of the input being awaited; every input after it is observed in finally (#60)
            try
            {
                var rr1 = await r1;
                if (rr1.IsFailure) return rr1.Error;

                next = 2;
                var rr2 = await r2;
                if (rr2.IsFailure) return rr2.Error;

                next = 3;
                var rr3 = await r3;
                if (rr3.IsFailure) return rr3.Error;

                next = 4;
                var rr4 = await r4;
                if (rr4.IsFailure) return rr4.Error;

                next = 5;
                var rr5 = await r5;
                if (rr5.IsFailure) return rr5.Error;

                return Result<Unit, E>.Success(Unit.Value);
            }
            finally
            {
                if (next < 2) DroppedTask.Observe(r2);
                if (next < 3) DroppedTask.Observe(r3);
                if (next < 4) DroppedTask.Observe(r4);
                if (next < 5) DroppedTask.Observe(r5);
            }
        }
#endif // NOPE_AWAITABLE
    }
}
