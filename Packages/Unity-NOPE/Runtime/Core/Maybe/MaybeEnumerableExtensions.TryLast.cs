using System;
using System.Collections.Generic;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeEnumerableExtensions
    {
        /// <summary>
        /// Tries to get the last element of the sequence.
        /// </summary>
        /// <remarks>
        /// <para>A last element that is <c>null</c> gives <see cref="Maybe{T}.None"/>, the same as an empty sequence
        /// (#62).</para>
        /// <para>An <see cref="IList{T}"/> or <see cref="IReadOnlyList{T}"/>, such as an array or a
        /// <see cref="List{T}"/>, is read by index: the call allocates nothing and does not walk the sequence (#103).</para>
        /// </remarks>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="source">The sequence to search.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static Maybe<T> TryLast<T>(
            this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            // #103: a list is read by index, as LINQ's Last() does, instead of walking every element.
            if (source is IList<T> list) return LastOf(list);
            if (source is IReadOnlyList<T> readOnlyList) return LastOf(readOnlyList);

            var found = false;
            var last = default(T);

            foreach (var item in source)
            {
                found = true;
                last = item;
            }
            return found ? Maybe<T>.From(last) : default(Maybe<T>);
        }

        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="source">The sequence to search.</param>
        /// <param name="predicate">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static Maybe<T> TryLast<T>(
            this IEnumerable<T> source,
            Func<T, bool> predicate)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));

            // #103: an array is read by index and a List<T> through its struct enumerator, so neither allocates. The
            // predicate still sees every element, in order, and a List<T> that it changes still throws, as before.
            if (source is T[] array) return LastIn(array, predicate);
            if (source is List<T> list) return LastIn(list, predicate);

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
                if (predicate(item))
                    result = Maybe<T>.From(item);
            return result;
        }

        private static Maybe<T> LastOf<T>(IList<T> list)
        {
            var count = list.Count;
            return count > 0 ? Maybe<T>.From(list[count - 1]) : default(Maybe<T>);
        }

        private static Maybe<T> LastOf<T>(IReadOnlyList<T> list)
        {
            var count = list.Count;
            return count > 0 ? Maybe<T>.From(list[count - 1]) : default(Maybe<T>);
        }

        private static Maybe<T> LastIn<T>(T[] array, Func<T, bool> predicate)
        {
            Maybe<T> result = default(Maybe<T>);
            for (var i = 0; i < array.Length; i++)
            {
                var item = array[i];
                if (predicate(item))
                    result = Maybe<T>.From(item);
            }
            return result;
        }

        private static Maybe<T> LastIn<T>(List<T> list, Func<T, bool> predicate)
        {
            Maybe<T> result = default(Maybe<T>);
            foreach (var item in list)
                if (predicate(item))
                    result = Maybe<T>.From(item);
            return result;
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template
        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="source">The sequence to search.</param>
        /// <param name="predicateAsync">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async UniTask<Maybe<T>> TryLast<T>(
            this IEnumerable<T> source,
            Func<T, UniTask<bool>> predicateAsync)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicateAsync == null) throw new ArgumentNullException(nameof(predicateAsync));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
            {
                if (await predicateAsync(item))
                    result = Maybe<T>.From(item);
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template
        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="source">The sequence to search.</param>
        /// <param name="predicateAwaitable">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async Awaitable<Maybe<T>> TryLast<T>(
            this IEnumerable<T> source,
            Func<T, Awaitable<bool>> predicateAwaitable)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (predicateAwaitable == null) throw new ArgumentNullException(nameof(predicateAwaitable));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
            {
                if (await predicateAwaitable(item))
                    result = Maybe<T>.From(item);
            }
            return result;
        }
#endif


#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template

        /// <summary>
        /// Tries to get the last element of the sequence.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static async UniTask<Maybe<T>> TryLast<T>(
            this UniTask<IEnumerable<T>> asyncSource)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");

            var found = false;
            var last = default(T);

            foreach (var item in source)
            {
                found = true;
                last = item;
            }
            return found ? Maybe<T>.From(last) : default(Maybe<T>);
        }

        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <param name="predicate">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async UniTask<Maybe<T>> TryLast<T>(
            this UniTask<IEnumerable<T>> asyncSource,
            Func<T, bool> predicate)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
                if (predicate(item))
                    result = Maybe<T>.From(item);
            return result;
        }

        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <param name="predicateAsync">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async UniTask<Maybe<T>> TryLast<T>(
            this UniTask<IEnumerable<T>> asyncSource,
            Func<T, UniTask<bool>> predicateAsync)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (predicateAsync == null) throw new ArgumentNullException(nameof(predicateAsync));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
            {
                if (await predicateAsync(item))
                    result = Maybe<T>.From(item);
            }
            return result;
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeEnumerableExtensions.TryLast.template
        /// <summary>
        /// Tries to get the last element of the sequence.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence is null.</exception>
        public static async Awaitable<Maybe<T>> TryLast<T>(
            this Awaitable<IEnumerable<T>> asyncSource)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");

            var found = false;
            var last = default(T);

            foreach (var item in source)
            {
                found = true;
                last = item;
            }
            return found ? Maybe<T>.From(last) : default(Maybe<T>);
        }

        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <param name="predicate">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async Awaitable<Maybe<T>> TryLast<T>(
            this Awaitable<IEnumerable<T>> asyncSource,
            Func<T, bool> predicate)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
                if (predicate(item))
                    result = Maybe<T>.From(item);
            return result;
        }

        /// <summary>
        /// Tries to get the last element of the sequence that satisfies a condition.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequence.</typeparam>
        /// <param name="asyncSource">The sequence to search.</param>
        /// <param name="predicateAwaitable">A function to test each element for a condition.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the last element that satisfies the condition if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the source sequence or predicate is null.</exception>
        public static async Awaitable<Maybe<T>> TryLast<T>(
            this Awaitable<IEnumerable<T>> asyncSource,
            Func<T, Awaitable<bool>> predicateAwaitable)
        {
            var source = await asyncSource;
            if (source == null) throw new ArgumentNullException(nameof(asyncSource), "The awaited sequence was null.");
            if (predicateAwaitable == null) throw new ArgumentNullException(nameof(predicateAwaitable));

            Maybe<T> result = default(Maybe<T>);
            foreach (var item in source)
            {
                if (await predicateAwaitable(item))
                    result = Maybe<T>.From(item);
            }
            return result;
        }
#endif
    }
}
