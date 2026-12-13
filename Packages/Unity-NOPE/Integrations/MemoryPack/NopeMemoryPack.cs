using MemoryPack;
using MemoryPack.Formatters;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.MemoryPack
{
    /// <summary>
    /// IL2CPP-safe registration entry points for NOPE's MemoryPack formatters.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Call <see cref="RegisterResult{T, TError}"/> and <see cref="RegisterMaybe{T}"/> once at startup for each
    /// closed instantiation you serialize. Each call statically registers the element formatter together with
    /// <see cref="ArrayFormatter{T}"/> and <see cref="ListFormatter{T}"/> without reflection or
    /// <c>MakeGenericType</c>, so IL2CPP AOT-compiles every closed generic formatter safely.
    /// </para>
    /// <para>
    /// Registration is idempotent and allocates nothing on repeat calls.
    /// </para>
    /// </remarks>
    public static class NopeMemoryPack
    {
        /// <summary>
        /// Registers the <see cref="Result{T, E}"/> formatter, <see cref="ArrayFormatter{T}"/>, and
        /// <see cref="ListFormatter{T}"/> for <see cref="Result{T, E}"/>.
        /// </summary>
        /// <typeparam name="T">The success value type.</typeparam>
        /// <typeparam name="TError">The failure error type.</typeparam>
        public static void RegisterResult<T, TError>()
        {
            MemoryPackFormatterProvider.Register(ResultRegistration<T, TError>.Formatter);
            MemoryPackFormatterProvider.Register(ResultRegistration<T, TError>.ArrayFormatter);
            MemoryPackFormatterProvider.Register(ResultRegistration<T, TError>.ListFormatter);
        }

        /// <summary>
        /// Registers the <see cref="Maybe{T}"/> formatter, <see cref="ArrayFormatter{T}"/>, and
        /// <see cref="ListFormatter{T}"/> for <see cref="Maybe{T}"/>.
        /// </summary>
        /// <typeparam name="T">The optional value type.</typeparam>
        public static void RegisterMaybe<T>()
        {
            MemoryPackFormatterProvider.Register(MaybeRegistration<T>.Formatter);
            MemoryPackFormatterProvider.Register(MaybeRegistration<T>.ArrayFormatter);
            MemoryPackFormatterProvider.Register(MaybeRegistration<T>.ListFormatter);
        }

        private static class ResultRegistration<T, TError>
        {
            public static readonly ResultFormatter<T, TError> Formatter = new ResultFormatter<T, TError>();
            public static readonly ArrayFormatter<Result<T, TError>> ArrayFormatter = new ArrayFormatter<Result<T, TError>>();
            public static readonly ListFormatter<Result<T, TError>> ListFormatter = new ListFormatter<Result<T, TError>>();
        }

        private static class MaybeRegistration<T>
        {
            public static readonly MaybeFormatter<T> Formatter = new MaybeFormatter<T>();
            public static readonly ArrayFormatter<Maybe<T>> ArrayFormatter = new ArrayFormatter<Maybe<T>>();
            public static readonly ListFormatter<Maybe<T>> ListFormatter = new ListFormatter<Maybe<T>>();
        }
    }
}
