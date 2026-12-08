// PROTOTYPE - not shipping code. A minimal re-implementation of the NOPE surface used by the audit
// scenarios, applying the non-breaking changes proposed in docs/design (same public shape, different body):
//
//   * extension methods read the fields directly instead of going through the checked Value/Error getters
//   * the checked getters use a non-inlined throw helper so the hot path stays small enough to inline
//   * field order is (value, isSuccess, error) so the bool packs next to the smaller neighbour
//   * MapSafe uses try/catch directly instead of Result.Of(() => ...) (no closure)
//   * CombineValues(params) fills the array in one pass (no LINQ)
//   * TState overloads (closure-free)
//   * UniTask overloads take a synchronous fast path when the source already completed successfully
//
// Compiled twice: NEXT_INLINE additionally marks the extension methods AggressiveInlining, so the cost and
// benefit of that single decision can be measured in isolation (time on each runtime, code size on IL2CPP).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NEXT_INLINE
namespace NopeNextInl
#else
namespace NopeNext
#endif
{
    internal static class Opt
    {
#if NEXT_INLINE
        public const MethodImplOptions Ext = MethodImplOptions.AggressiveInlining;
#else
        public const MethodImplOptions Ext = 0;
#endif
        public const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;
    }

    internal static class ThrowHelper
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NoValue() => throw new InvalidOperationException("Attempted to access Value of a failed Result.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void NoError() => throw new InvalidOperationException("Attempted to access Error of a successful Result.");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void MaybeNoValue() => throw new InvalidOperationException("No value in Maybe.");
    }

    public readonly struct Unit
    {
        public static readonly Unit Value = default;
    }

    public readonly struct Result<T, E>
    {
        internal readonly T _value;
        internal readonly bool _isSuccess;
        internal readonly E _error;

        [MethodImpl(Opt.Inline)]
        internal Result(T value)
        {
            _value = value;
            _isSuccess = true;
            _error = default;
        }

        [MethodImpl(Opt.Inline)]
        internal Result(E error, bool unused)
        {
            _value = default;
            _isSuccess = false;
            _error = error;
        }

        public bool IsSuccess { [MethodImpl(Opt.Inline)] get => _isSuccess; }
        public bool IsFailure { [MethodImpl(Opt.Inline)] get => !_isSuccess; }

        public T Value
        {
            [MethodImpl(Opt.Inline)]
            get
            {
                if (!_isSuccess) ThrowHelper.NoValue();
                return _value;
            }
        }

        public E Error
        {
            [MethodImpl(Opt.Inline)]
            get
            {
                if (_isSuccess) ThrowHelper.NoError();
                return _error;
            }
        }

        [MethodImpl(Opt.Inline)] public static Result<T, E> Success(T value) => new Result<T, E>(value);
        [MethodImpl(Opt.Inline)] public static Result<T, E> Failure(E error) => new Result<T, E>(error, false);
        [MethodImpl(Opt.Inline)] public static implicit operator Result<T, E>(T value) => new Result<T, E>(value);
        [MethodImpl(Opt.Inline)] public static implicit operator Result<T, E>(E error) => new Result<T, E>(error, false);
    }

    public static class Result
    {
        public static Result<T, E> Of<T, E>(Func<T> func, Func<Exception, E> errorConverter)
        {
            try { return new Result<T, E>(func()); }
            catch (Exception ex) { return new Result<T, E>(errorConverter(ex), false); }
        }

        public static Result<(T1, T2, T3), E> CombineValues<T1, T2, T3, E>(Result<T1, E> r1, Result<T2, E> r2, Result<T3, E> r3)
        {
            if (!r1._isSuccess) return new Result<(T1, T2, T3), E>(r1._error, false);
            if (!r2._isSuccess) return new Result<(T1, T2, T3), E>(r2._error, false);
            if (!r3._isSuccess) return new Result<(T1, T2, T3), E>(r3._error, false);
            return new Result<(T1, T2, T3), E>((r1._value, r2._value, r3._value));
        }

        public static Result<T[], E> CombineValues<T, E>(params Result<T, E>[] results)
        {
            // two passes, like the shipping code: nothing is allocated when any input failed
            for (int i = 0; i < results.Length; i++)
                if (!results[i]._isSuccess) return new Result<T[], E>(results[i]._error, false);

            var values = new T[results.Length];
            for (int i = 0; i < values.Length; i++)
                values[i] = results[i]._value;
            return new Result<T[], E>(values);
        }
    }

    public static class ResultExtensions
    {
        // ---------------- sync core ----------------

        [MethodImpl(Opt.Ext)]
        public static Result<TNew, E> Map<T, TNew, E>(this Result<T, E> result, Func<T, TNew> selector)
            => result._isSuccess ? new Result<TNew, E>(selector(result._value)) : new Result<TNew, E>(result._error, false);

        [MethodImpl(Opt.Ext)]
        public static Result<TNew, E> Bind<T, TNew, E>(this Result<T, E> result, Func<T, Result<TNew, E>> binder)
            => result._isSuccess ? binder(result._value) : new Result<TNew, E>(result._error, false);

        [MethodImpl(Opt.Ext)]
        public static Result<T, E> Tap<T, E>(this Result<T, E> result, Action<T> action)
        {
            if (result._isSuccess) action(result._value);
            return result;
        }

        [MethodImpl(Opt.Ext)]
        public static Result<T, E> Ensure<T, E>(this Result<T, E> result, Func<T, bool> predicate, E error)
        {
            if (result._isSuccess && !predicate(result._value)) return new Result<T, E>(error, false);
            return result;
        }

        [MethodImpl(Opt.Ext)]
        public static TResult Match<T, E, TResult>(this Result<T, E> result, Func<T, TResult> onSuccess, Func<E, TResult> onFailure)
            => result._isSuccess ? onSuccess(result._value) : onFailure(result._error);

        public static Result<TNew, E> MapSafe<T, TNew, E>(this Result<T, E> result, Func<T, TNew> selector, Func<Exception, E> errorHandler)
        {
            if (!result._isSuccess) return new Result<TNew, E>(result._error, false);
            try { return new Result<TNew, E>(selector(result._value)); }
            catch (Exception ex) { return new Result<TNew, E>(errorHandler(ex), false); }
        }

        // ---------------- closure-free TState overloads (R3 convention: state first, lambda gets (value, state)) ----------------

        [MethodImpl(Opt.Ext)]
        public static Result<TNew, E> Map<T, TState, TNew, E>(this Result<T, E> result, TState state, Func<T, TState, TNew> selector)
            => result._isSuccess ? new Result<TNew, E>(selector(result._value, state)) : new Result<TNew, E>(result._error, false);

        [MethodImpl(Opt.Ext)]
        public static Result<TNew, E> Bind<T, TState, TNew, E>(this Result<T, E> result, TState state, Func<T, TState, Result<TNew, E>> binder)
            => result._isSuccess ? binder(result._value, state) : new Result<TNew, E>(result._error, false);

        [MethodImpl(Opt.Ext)]
        public static Result<T, E> Tap<T, TState, E>(this Result<T, E> result, TState state, Action<T, TState> action)
        {
            if (result._isSuccess) action(result._value, state);
            return result;
        }

        [MethodImpl(Opt.Ext)]
        public static Result<T, E> Ensure<T, TState, E>(this Result<T, E> result, TState state, Func<T, TState, bool> predicate, E error)
        {
            if (result._isSuccess && !predicate(result._value, state)) return new Result<T, E>(error, false);
            return result;
        }

#if NOPE_UNITASK
        // ---------------- UniTask: synchronous fast path when the source already completed successfully ----------------
        // Exceptions thrown by user delegates on the fast path are still delivered through the returned UniTask
        // (FromException maps OperationCanceledException to a canceled task), so observable behaviour is unchanged.

        public static UniTask<Result<TNew, E>> Map<T, TNew, E>(this UniTask<Result<T, E>> asyncResult, Func<T, TNew> selector)
        {
            if (asyncResult.Status == UniTaskStatus.Succeeded)
            {
                var result = asyncResult.GetAwaiter().GetResult();
                if (!result._isSuccess) return new UniTask<Result<TNew, E>>(new Result<TNew, E>(result._error, false));
                try { return new UniTask<Result<TNew, E>>(new Result<TNew, E>(selector(result._value))); }
                catch (Exception ex) { return UniTask.FromException<Result<TNew, E>>(ex); }
            }
            return MapCore(asyncResult, selector);
        }

        static async UniTask<Result<TNew, E>> MapCore<T, TNew, E>(UniTask<Result<T, E>> asyncResult, Func<T, TNew> selector)
        {
            var result = await asyncResult;
            return result._isSuccess ? new Result<TNew, E>(selector(result._value)) : new Result<TNew, E>(result._error, false);
        }

        public static UniTask<Result<TNew, E>> Bind<T, TNew, E>(this UniTask<Result<T, E>> asyncResult, Func<T, UniTask<Result<TNew, E>>> asyncBinder)
        {
            if (asyncResult.Status == UniTaskStatus.Succeeded)
            {
                var result = asyncResult.GetAwaiter().GetResult();
                if (!result._isSuccess) return new UniTask<Result<TNew, E>>(new Result<TNew, E>(result._error, false));
                try { return asyncBinder(result._value); } // hand the binder's task straight back: no state machine at all
                catch (Exception ex) { return UniTask.FromException<Result<TNew, E>>(ex); }
            }
            return BindCore(asyncResult, asyncBinder);
        }

        static async UniTask<Result<TNew, E>> BindCore<T, TNew, E>(UniTask<Result<T, E>> asyncResult, Func<T, UniTask<Result<TNew, E>>> asyncBinder)
        {
            var result = await asyncResult;
            return result._isSuccess ? await asyncBinder(result._value) : new Result<TNew, E>(result._error, false);
        }

        public static UniTask<Result<T, E>> Ensure<T, E>(this UniTask<Result<T, E>> asyncResult, Func<T, bool> predicate, E error)
        {
            if (asyncResult.Status == UniTaskStatus.Succeeded)
            {
                var result = asyncResult.GetAwaiter().GetResult();
                try
                {
                    if (result._isSuccess && !predicate(result._value)) return new UniTask<Result<T, E>>(new Result<T, E>(error, false));
                    return new UniTask<Result<T, E>>(result);
                }
                catch (Exception ex) { return UniTask.FromException<Result<T, E>>(ex); }
            }
            return EnsureCore(asyncResult, predicate, error);
        }

        static async UniTask<Result<T, E>> EnsureCore<T, E>(UniTask<Result<T, E>> asyncResult, Func<T, bool> predicate, E error)
        {
            var result = await asyncResult;
            if (result._isSuccess && !predicate(result._value)) return new Result<T, E>(error, false);
            return result;
        }

        public static UniTask<Result<T, E>> Tap<T, E>(this UniTask<Result<T, E>> asyncResult, Action<T> action)
        {
            if (asyncResult.Status == UniTaskStatus.Succeeded)
            {
                var result = asyncResult.GetAwaiter().GetResult();
                try
                {
                    if (result._isSuccess) action(result._value);
                    return new UniTask<Result<T, E>>(result);
                }
                catch (Exception ex) { return UniTask.FromException<Result<T, E>>(ex); }
            }
            return TapCore(asyncResult, action);
        }

        static async UniTask<Result<T, E>> TapCore<T, E>(UniTask<Result<T, E>> asyncResult, Action<T> action)
        {
            var result = await asyncResult;
            if (result._isSuccess) action(result._value);
            return result;
        }

        /// <summary>Async MapSafe without Result.Of: one state machine, no closure.</summary>
        public static UniTask<Result<TNew, E>> MapSafe<T, TNew, E>(this UniTask<Result<T, E>> asyncResult, Func<T, UniTask<TNew>> asyncSelector, Func<Exception, E> errorHandler)
        {
            if (asyncResult.Status == UniTaskStatus.Succeeded)
            {
                var result = asyncResult.GetAwaiter().GetResult();
                if (!result._isSuccess) return new UniTask<Result<TNew, E>>(new Result<TNew, E>(result._error, false));
                UniTask<TNew> inner;
                try { inner = asyncSelector(result._value); }
                catch (Exception ex) { return FromHandler<TNew, E>(errorHandler, ex); }
                if (inner.Status == UniTaskStatus.Succeeded)
                    return new UniTask<Result<TNew, E>>(new Result<TNew, E>(inner.GetAwaiter().GetResult()));
                return MapSafeInner(inner, errorHandler);
            }
            return MapSafeCore(asyncResult, asyncSelector, errorHandler);
        }

        static UniTask<Result<TNew, E>> FromHandler<TNew, E>(Func<Exception, E> errorHandler, Exception ex)
        {
            try { return new UniTask<Result<TNew, E>>(new Result<TNew, E>(errorHandler(ex), false)); }
            catch (Exception ex2) { return UniTask.FromException<Result<TNew, E>>(ex2); }
        }

        static async UniTask<Result<TNew, E>> MapSafeInner<TNew, E>(UniTask<TNew> inner, Func<Exception, E> errorHandler)
        {
            try { return new Result<TNew, E>(await inner); }
            catch (Exception ex) { return new Result<TNew, E>(errorHandler(ex), false); }
        }

        static async UniTask<Result<TNew, E>> MapSafeCore<T, TNew, E>(UniTask<Result<T, E>> asyncResult, Func<T, UniTask<TNew>> asyncSelector, Func<Exception, E> errorHandler)
        {
            var result = await asyncResult;
            if (!result._isSuccess) return new Result<TNew, E>(result._error, false);
            try { return new Result<TNew, E>(await asyncSelector(result._value)); }
            catch (Exception ex) { return new Result<TNew, E>(errorHandler(ex), false); }
        }
#endif
    }

    public readonly struct Maybe<T>
    {
        internal readonly bool _hasValue;
        internal readonly T _value;

        [MethodImpl(Opt.Inline)]
        internal Maybe(T value, bool hasValue)
        {
            _value = value;
            _hasValue = hasValue;
        }

        public bool HasValue { [MethodImpl(Opt.Inline)] get => _hasValue; }
        public bool HasNoValue { [MethodImpl(Opt.Inline)] get => !_hasValue; }

        public T Value
        {
            [MethodImpl(Opt.Inline)]
            get
            {
                if (!_hasValue) ThrowHelper.MaybeNoValue();
                return _value;
            }
        }

        [MethodImpl(Opt.Inline)]
        public static Maybe<T> From(T value) => value == null ? default : new Maybe<T>(value, true);

        public static Maybe<T> None { [MethodImpl(Opt.Inline)] get => default; }

        [MethodImpl(Opt.Inline)] public static implicit operator Maybe<T>(T value) => From(value);
    }

    public static class MaybeExtensions
    {
        [MethodImpl(Opt.Ext)]
        public static Maybe<TNew> Map<T, TNew>(this Maybe<T> maybe, Func<T, TNew> selector)
            => maybe._hasValue ? Maybe<TNew>.From(selector(maybe._value)) : default;

        [MethodImpl(Opt.Ext)]
        public static Maybe<T> Where<T>(this Maybe<T> maybe, Func<T, bool> predicate)
            => maybe._hasValue && predicate(maybe._value) ? maybe : default;

        [MethodImpl(Opt.Ext)]
        public static T GetValueOrDefault<T>(this Maybe<T> maybe, T defaultValue = default)
            => maybe._hasValue ? maybe._value : defaultValue;

        [MethodImpl(Opt.Ext)]
        public static Result<T, E> ToResult<T, E>(this Maybe<T> maybe, E error)
            => maybe._hasValue ? new Result<T, E>(maybe._value) : new Result<T, E>(error, false);

        /// <summary>Concrete Dictionary overload: avoids interface dispatch through IDictionary.</summary>
        [MethodImpl(Opt.Ext)]
        public static Maybe<TValue> TryFind<TKey, TValue>(this Dictionary<TKey, TValue> dict, TKey key)
            => dict.TryGetValue(key, out var value) ? Maybe<TValue>.From(value) : default;
    }
}
