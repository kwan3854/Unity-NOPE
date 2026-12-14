#nullable enable

using System;
using System.Collections.Generic;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeDictionaryExtensions.TryFind.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeDictionaryExtensions.TryFind.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeDictionaryExtensions
    {
        /// <summary>
        /// Tries to find a value in the dictionary by the specified key.
        /// </summary>
        /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
        /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
        /// <param name="dict">The dictionary to search.</param>
        /// <param name="key">The key to locate in the dictionary.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the value if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the dictionary is null.</exception>
        public static Maybe<TValue> TryFind<TKey, TValue>(
            this IDictionary<TKey, TValue> dict,
            TKey key)
        {
            if (dict == null) throw new ArgumentNullException(nameof(dict));
            return dict.TryGetValue(key, out var value)
                ? Maybe<TValue>.From(value)
                : default(Maybe<TValue>);
        }

        /// <summary>
        /// Tries to find a value in the dictionary by the specified key.
        /// </summary>
        /// <remarks>
        /// Calls <see cref="Dictionary{TKey, TValue}.TryGetValue"/> directly instead of through
        /// <see cref="IDictionary{TKey, TValue}"/> (#103). A <see cref="Dictionary{TKey, TValue}"/>, or a class derived
        /// from it, binds here.
        /// </remarks>
        /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
        /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
        /// <param name="dict">The dictionary to search.</param>
        /// <param name="key">The key to locate in the dictionary.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the value if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the dictionary is null.</exception>
        public static Maybe<TValue> TryFind<TKey, TValue>(
            this Dictionary<TKey, TValue> dict,
            TKey key)
            where TKey : notnull
        {
            if (dict == null) throw new ArgumentNullException(nameof(dict));
            return dict.TryGetValue(key, out var value)
                ? Maybe<TValue>.From(value)
                : default(Maybe<TValue>);
        }

        /// <summary>
        /// Tries to find a value in the read-only dictionary by the specified key.
        /// </summary>
        /// <remarks>
        /// <paramref name="key"/> is an <c>in</c> parameter so that a type that implements both
        /// <see cref="IDictionary{TKey, TValue}"/> and <see cref="IReadOnlyDictionary{TKey, TValue}"/> keeps binding to
        /// the <see cref="IDictionary{TKey, TValue}"/> overload. Pass the key as usual, without <c>in</c>.
        /// </remarks>
        /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
        /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
        /// <param name="dict">The dictionary to search.</param>
        /// <param name="key">The key to locate in the dictionary.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the value if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the dictionary is null.</exception>
        public static Maybe<TValue> TryFind<TKey, TValue>(
            this IReadOnlyDictionary<TKey, TValue> dict,
            in TKey key)
        {
            // Keep `in` on the key (#103); it is not a performance choice. SortedDictionary, ConcurrentDictionary,
            // ReadOnlyDictionary, SortedList and user types implement both IDictionary<,> and IReadOnlyDictionary<,>.
            // For such a receiver neither interface conversion is better, so with a by-value key the call
            // `sorted.TryFind(k)` is CS0121 and every 1.7.0 call of that shape stops compiling. With `in`, a key passed
            // without `in` prefers the by-value parameter of the IDictionary<,> overload, which keeps the call where it
            // was. Pinned on Roslyn 3.8, 4.3 and 5.6 by dotnet/tests/NOPE.Analyzers.Tests/CollectionHelperBindingTests,
            // and by Assets/Tests/Suite/Collections/TryFindOverloadTests in every Unity build.
            if (dict == null) throw new ArgumentNullException(nameof(dict));
            return dict.TryGetValue(key, out var value)
                ? Maybe<TValue>.From(value)
                : default(Maybe<TValue>);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeDictionaryExtensions.TryFind.template#TryFind
        /// <summary>
        /// Tries to find a value in the dictionary by the specified key.
        /// </summary>
        /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
        /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
        /// <param name="asyncDict">The dictionary to search.</param>
        /// <param name="key">The key to locate in the dictionary.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the value if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the dictionary is null.</exception>
        public static async UniTask<Maybe<TValue>> TryFind<TKey, TValue>(
            this UniTask<IDictionary<TKey, TValue>> asyncDict,
            TKey key)
        {
            var dict = await asyncDict;
            if (dict == null)
                throw new ArgumentNullException(nameof(asyncDict), "The awaited dictionary was null.");
            return dict.TryGetValue(key, out var value)
                ? Maybe<TValue>.From(value)
                : default(Maybe<TValue>);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Maybe/MaybeDictionaryExtensions.TryFind.template#TryFind
        /// <summary>
        /// Tries to find a value in the dictionary by the specified key.
        /// </summary>
        /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
        /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
        /// <param name="asyncDict">The dictionary to search.</param>
        /// <param name="key">The key to locate in the dictionary.</param>
        /// <returns>A <see cref="Maybe{T}"/> containing the value if found; otherwise, <see cref="Maybe{T}.None"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if the dictionary is null.</exception>
        public static async Awaitable<Maybe<TValue>> TryFind<TKey, TValue>(
            this Awaitable<IDictionary<TKey, TValue>> asyncDict,
            TKey key)
        {
            var dict = await asyncDict;
            if (dict == null)
                throw new ArgumentNullException(nameof(asyncDict), "The awaited dictionary was null.");
            return dict.TryGetValue(key, out var value)
                ? Maybe<TValue>.From(value)
                : default(Maybe<TValue>);
        }
#endif
    }
}
