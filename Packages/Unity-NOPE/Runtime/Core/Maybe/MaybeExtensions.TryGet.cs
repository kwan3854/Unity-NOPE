#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace NOPE.Runtime.Core.Maybe
{
    public static partial class MaybeExtensions
    {
        /// <summary>
        /// Tries to get the value from a <see cref="Maybe{T}"/>.
        /// </summary>
        /// <returns>True if the Maybe has a value, false otherwise.</returns>
        public static bool TryGetValue<T>(this Maybe<T> maybe, [MaybeNullWhen(false)] out T value)
        {
            value = default;
            if (!maybe._hasValue) return false;
            value = maybe._value;
            return true;
        }
    }
}
