#nullable enable

using System;
using System.Collections.Generic;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeEnumerableExtensions
    {
        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="source">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <returns>An <see cref="IEnumerable{T}"/> containing the values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static IEnumerable<T> Choose<T>(
            this IEnumerable<Maybe<T>> source)
        {
            // Validate at the call, enumerate lazily (#61).
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            return ChooseIterator(source);
        }

        private static IEnumerable<T> ChooseIterator<T>(IEnumerable<Maybe<T>> source)
        {
            foreach (var maybe in source)
                if (maybe._hasValue)
                    yield return maybe._value;
        }

        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="source">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selector">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static IEnumerable<TResult> Choose<T, TResult>(
            this IEnumerable<Maybe<T>> source,
            Func<T, TResult> selector)
        {
            // Validate at the call, enumerate lazily (#61).
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (selector == null)
                throw new ArgumentNullException(nameof(selector));

            return ChooseIterator(source, selector);
        }

        private static IEnumerable<TResult> ChooseIterator<T, TResult>(
            IEnumerable<Maybe<T>> source,
            Func<T, TResult> selector)
        {
            foreach (var maybe in source)
                if (maybe._hasValue)
                    yield return selector(maybe._value);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template#SyncSource
        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="source">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selectorAsync">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async UniTask<IEnumerable<TResult>> Choose<T, TResult>(
            this IEnumerable<Maybe<T>> source,
            Func<T, UniTask<TResult>> selectorAsync)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (selectorAsync == null)
                throw new ArgumentNullException(nameof(selectorAsync));

            var results = new List<TResult>();
            foreach (var maybe in source)
            {
                if (maybe._hasValue)
                {
                    var transformed = await selectorAsync(maybe._value);
                    results.Add(transformed);
                }
            }
            return results;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template#SyncSource
        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="source">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selectorAwaitable">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async Awaitable<IEnumerable<TResult>> Choose<T, TResult>(
            this IEnumerable<Maybe<T>> source,
            Func<T, Awaitable<TResult>> selectorAwaitable)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (selectorAwaitable == null)
                throw new ArgumentNullException(nameof(selectorAwaitable));

            var results = new List<TResult>();
            foreach (var maybe in source)
            {
                if (maybe._hasValue)
                {
                    var transformed = await selectorAwaitable(maybe._value);
                    results.Add(transformed);
                }
            }
            return results;
        }
#endif

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template#AsyncSource
        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <returns>An <see cref="IEnumerable{T}"/> containing the values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static async UniTask<IEnumerable<T>> Choose<T>(
            this UniTask<IEnumerable<Maybe<T>>> asyncSource)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");

            var results = new List<T>();
            foreach (var maybe in source)
                if (maybe._hasValue)
                    results.Add(maybe._value);

            return results;
        }

        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selector">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async UniTask<IEnumerable<TResult>> Choose<T, TResult>(
            this UniTask<IEnumerable<Maybe<T>>> asyncSource,
            Func<T, TResult> selector)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (selector == null)
                throw new ArgumentNullException(nameof(selector));

            var results = new List<TResult>();
            foreach (var maybe in source)
                if (maybe._hasValue)
                    results.Add(selector(maybe._value));
            return results;
        }

        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selectorAsync">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async UniTask<IEnumerable<TResult>> Choose<T, TResult>(
            this UniTask<IEnumerable<Maybe<T>>> asyncSource,
            Func<T, UniTask<TResult>> selectorAsync)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (selectorAsync == null)
                throw new ArgumentNullException(nameof(selectorAsync));

            var results = new List<TResult>();
            foreach (var maybe in source)
            {
                if (maybe._hasValue)
                {
                    var transformed = await selectorAsync(maybe._value);
                    results.Add(transformed);
                }
            }
            return results;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.Choose.template#AsyncSource
        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <returns>An <see cref="IEnumerable{T}"/> containing the values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static async Awaitable<IEnumerable<T>> Choose<T>(
            this Awaitable<IEnumerable<Maybe<T>>> asyncSource)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");

            var results = new List<T>();
            foreach (var maybe in source)
                if (maybe._hasValue)
                    results.Add(maybe._value);

            return results;
        }

        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selector">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async Awaitable<IEnumerable<TResult>> Choose<T, TResult>(
            this Awaitable<IEnumerable<Maybe<T>>> asyncSource,
            Func<T, TResult> selector)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (selector == null)
                throw new ArgumentNullException(nameof(selector));

            var results = new List<TResult>();
            foreach (var maybe in source)
                if (maybe._hasValue)
                    results.Add(selector(maybe._value));
            return results;
        }

        /// <summary>
        /// Filters a sequence of <see cref="Maybe{T}"/> values, projects each value into a new form, and returns only those that have a value.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the source sequence.</typeparam>
        /// <typeparam name="TResult">The type of the value returned by the selector.</typeparam>
        /// <param name="asyncSource">The sequence of <see cref="Maybe{T}"/> values.</param>
        /// <param name="selectorAwaitable">A transform function to apply to each value.</param>
        /// <returns>An <see cref="IEnumerable{TResult}"/> containing the transformed values that are present.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or selector is null.</exception>
        public static async Awaitable<IEnumerable<TResult>> Choose<T, TResult>(
            this Awaitable<IEnumerable<Maybe<T>>> asyncSource,
            Func<T, Awaitable<TResult>> selectorAwaitable)
        {
            var source = await asyncSource;
            if (source == null)
                throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (selectorAwaitable == null)
                throw new ArgumentNullException(nameof(selectorAwaitable));

            var results = new List<TResult>();
            foreach (var maybe in source)
            {
                if (maybe._hasValue)
                {
                    var transformed = await selectorAwaitable(maybe._value);
                    results.Add(transformed);
                }
            }
            return results;
        }
#endif
    }
}
