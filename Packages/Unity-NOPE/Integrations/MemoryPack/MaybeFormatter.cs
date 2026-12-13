using System.Globalization;
using System.Runtime.CompilerServices;
using MemoryPack;
using NOPE.Runtime.Core.Maybe;

namespace NOPE.MemoryPack
{
    /// <summary>
    /// MemoryPack formatter for <see cref="Maybe{T}"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// When <typeparamref name="T"/> is or contains a reference type, the wire format is a single tag byte:
    /// <c>0</c> for <see cref="Maybe{T}.None"/> (1 byte total), or <c>1</c> followed directly by the serialized
    /// value payload (payload + 1 byte).
    /// </para>
    /// <para>
    /// When <typeparamref name="T"/> is unmanaged, MemoryPack's top-level serializer, array writers, and source
    /// generator serialize <see cref="Maybe{T}"/> directly via its native layout without invoking formatters.
    /// Following MemoryPack's own <c>NullableFormatter&lt;T&gt;</c>, this formatter delegates to
    /// <c>DangerousWriteUnmanaged</c> / <c>DangerousReadUnmanaged</c> so collections that go through
    /// <see cref="MemoryPackFormatterProvider"/> use the same wire format and avoid runtime
    /// <c>MakeGenericType</c> under IL2CPP.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The optional value type.</typeparam>
    internal sealed class MaybeFormatter<T> : MemoryPackFormatter<Maybe<T>>
    {
        private const byte NoneTag = 0;
        private const byte SomeTag = 1;

        /// <inheritdoc/>
#if !UNITY_5_3_OR_NEWER || NET7_0_OR_GREATER
        public override void Serialize<TBufferWriter>(
            ref MemoryPackWriter<TBufferWriter> writer,
            scoped ref Maybe<T> value)
#else
        public override void Serialize<TBufferWriter>(
            ref MemoryPackWriter<TBufferWriter> writer,
            ref Maybe<T> value)
#endif
        {
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<Maybe<T>>())
            {
                writer.DangerousWriteUnmanaged(value);
                return;
            }

            if (value.HasValue)
            {
                writer.WriteUnmanaged(SomeTag);
                writer.WriteValue(value.Value);
            }
            else
            {
                writer.WriteUnmanaged(NoneTag);
            }
        }

        /// <inheritdoc/>
#if !UNITY_5_3_OR_NEWER || NET7_0_OR_GREATER
        public override void Deserialize(
            ref MemoryPackReader reader,
            scoped ref Maybe<T> value)
#else
        public override void Deserialize(
            ref MemoryPackReader reader,
            ref Maybe<T> value)
#endif
        {
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<Maybe<T>>())
            {
                reader.DangerousReadUnmanaged(out value);
                return;
            }

            reader.ReadUnmanaged(out byte tag);
            if (tag == NoneTag)
            {
                value = Maybe<T>.None;
            }
            else if (tag == SomeTag)
            {
                var item = reader.ReadValue<T>();
                if (item == null)
                {
                    MemoryPackSerializationException.ThrowMessage(
                        "Invalid Maybe: tag 1 (Some) with a null value.");
                }

                value = Maybe<T>.From(item);
            }
            else
            {
                MemoryPackSerializationException.ThrowMessage(
                    "Invalid Maybe tag byte: " + tag.ToString(CultureInfo.InvariantCulture) +
                    ". Expected 0 (None) or 1 (Some).");
            }
        }
    }
}
