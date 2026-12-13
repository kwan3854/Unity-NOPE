using System.Globalization;
using System.Runtime.CompilerServices;
using MemoryPack;
using NOPE.Runtime.Core.Result;

namespace NOPE.MemoryPack
{
    /// <summary>
    /// MemoryPack formatter for <see cref="Result{T, E}"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// When <see cref="Result{T, E}"/> contains a reference (either <typeparamref name="T"/> or
    /// <typeparamref name="TError"/> is or contains a reference type), the wire format is a single tag byte
    /// (<c>0</c> = failure, <c>1</c> = success) followed directly by the serialized error or value payload
    /// (payload + 1 byte). <c>default(Result&lt;T, TError&gt;)</c> is a failure and serializes as tag <c>0</c>
    /// plus <c>default(TError)</c>.
    /// </para>
    /// <para>
    /// When both <typeparamref name="T"/> and <typeparamref name="TError"/> are unmanaged, MemoryPack's
    /// top-level serializer, array writers, and source generator serialize the struct directly via its native
    /// layout without invoking formatters. Following MemoryPack's own <c>NullableFormatter&lt;T&gt;</c>,
    /// this formatter delegates to <c>DangerousWriteUnmanaged</c> / <c>DangerousReadUnmanaged</c> so
    /// collections that go through <see cref="MemoryPackFormatterProvider"/> (such as <c>List&lt;T&gt;</c>
    /// on <c>netstandard2.1</c> or <c>Dictionary&lt;string, T&gt;</c>) use the same wire format and avoid
    /// runtime <c>MakeGenericType</c> under IL2CPP.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <typeparam name="TError">The failure error type.</typeparam>
    internal sealed class ResultFormatter<T, TError> : MemoryPackFormatter<Result<T, TError>>
    {
        private const byte FailureTag = 0;
        private const byte SuccessTag = 1;

        /// <inheritdoc/>
#if !UNITY_5_3_OR_NEWER || NET7_0_OR_GREATER
        public override void Serialize<TBufferWriter>(
            ref MemoryPackWriter<TBufferWriter> writer,
            scoped ref Result<T, TError> value)
#else
        public override void Serialize<TBufferWriter>(
            ref MemoryPackWriter<TBufferWriter> writer,
            ref Result<T, TError> value)
#endif
        {
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<Result<T, TError>>())
            {
                writer.DangerousWriteUnmanaged(value);
                return;
            }

            if (value.IsSuccess)
            {
                writer.WriteUnmanaged(SuccessTag);
                if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>())
                {
                    writer.DangerousWriteUnmanaged(value.Value);
                }
                else
                {
                    writer.WriteValue(value.Value);
                }
            }
            else
            {
                writer.WriteUnmanaged(FailureTag);
                if (!RuntimeHelpers.IsReferenceOrContainsReferences<TError>())
                {
                    writer.DangerousWriteUnmanaged(value.Error);
                }
                else
                {
                    writer.WriteValue(value.Error);
                }
            }
        }

        /// <inheritdoc/>
#if !UNITY_5_3_OR_NEWER || NET7_0_OR_GREATER
        public override void Deserialize(
            ref MemoryPackReader reader,
            scoped ref Result<T, TError> value)
#else
        public override void Deserialize(
            ref MemoryPackReader reader,
            ref Result<T, TError> value)
#endif
        {
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<Result<T, TError>>())
            {
                reader.DangerousReadUnmanaged(out value);
                return;
            }

            reader.ReadUnmanaged(out byte tag);
            if (tag == SuccessTag)
            {
                T ok;
                if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>())
                {
                    reader.DangerousReadUnmanaged(out ok);
                }
                else
                {
                    ok = reader.ReadValue<T>();
                }

                value = Result<T, TError>.Success(ok);
            }
            else if (tag == FailureTag)
            {
                TError error;
                if (!RuntimeHelpers.IsReferenceOrContainsReferences<TError>())
                {
                    reader.DangerousReadUnmanaged(out error);
                }
                else
                {
                    error = reader.ReadValue<TError>();
                }

                value = Result<T, TError>.Failure(error);
            }
            else
            {
                MemoryPackSerializationException.ThrowMessage(
                    "Invalid Result tag byte: " + tag.ToString(CultureInfo.InvariantCulture) +
                    ". Expected 0 (Failure) or 1 (Success).");
            }
        }
    }
}
