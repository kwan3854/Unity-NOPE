using System;
using System.Buffers;
using System.Collections.Generic;
using MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Coexistence.Tests.MemoryPack
{
    public enum SampleErrorCode
    {
        None = 0,
        NotFound = 1,
        Timeout = 2,
        Sentinel = 0x11223344,
    }

    /// <summary>Sentinel type used solely to verify unregistered lookup failure and subsequent recovery.</summary>
    [MemoryPackable]
    public sealed partial class UnregisteredSentinel
    {
        public int Value { get; set; }
    }

    [MemoryPackable]
    public sealed partial class SamplePayload : IEquatable<SamplePayload>
    {
        public int Id { get; set; }
        public string Name { get; set; }

        public bool Equals(SamplePayload other)
        {
            if (ReferenceEquals(other, null))
            {
                return false;
            }

            return Id == other.Id && string.Equals(Name, other.Name, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => Equals(obj as SamplePayload);

        public override int GetHashCode()
        {
            unchecked
            {
                return (Id * 397) ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0);
            }
        }
    }

    /// <summary>A struct that contains a reference type (string), so it is not unmanaged.</summary>
    [MemoryPackable]
    public partial struct ReferenceStruct : IEquatable<ReferenceStruct>
    {
        public int Id { get; set; }
        public string Tag { get; set; }

        public bool Equals(ReferenceStruct other) =>
            Id == other.Id && string.Equals(Tag, other.Tag, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ReferenceStruct other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (Id * 397) ^ (Tag != null ? StringComparer.Ordinal.GetHashCode(Tag) : 0);
            }
        }
    }

    [MemoryPackable]
    public sealed partial class ResultEnvelope
    {
        // Unmanaged Result and Maybe need no [MemoryPackAllowSerialize].
        public Result<int, SampleErrorCode> UnmanagedResult { get; set; }
        public Maybe<int> UnmanagedMaybe { get; set; }

        // Reference-containing Result and Maybe need [MemoryPackAllowSerialize] on direct fields.
        [MemoryPackAllowSerialize]
        public Result<string, string> RefResult { get; set; }

        [MemoryPackAllowSerialize]
        public Result<int, string> MixedResult { get; set; }

        [MemoryPackAllowSerialize]
        public Result<string, SampleErrorCode> RefValueUnmanagedErrorResult { get; set; }

        [MemoryPackAllowSerialize]
        public Maybe<string> RefMaybe { get; set; }

        [MemoryPackAllowSerialize]
        public Maybe<SamplePayload> PayloadMaybe { get; set; }

        // Collections of Result and Maybe need no [MemoryPackAllowSerialize]; MemoryPack.Generator
        // also emits AOT collection-formatter registrations for them.
        public List<Result<string, string>> ResultList { get; set; }
        public Result<int, SampleErrorCode>[] UnmanagedResultArray { get; set; }
        public Dictionary<string, Maybe<string>> MaybeMap { get; set; }
        public Dictionary<string, Result<int, SampleErrorCode>> UnmanagedResultMap { get; set; }
    }

    [MemoryPackable(GenerateType.VersionTolerant)]
    public sealed partial class VersionTolerantEnvelopeV1
    {
        [MemoryPackOrder(0)]
        public int Version { get; set; }

        [MemoryPackOrder(1)]
        [MemoryPackAllowSerialize]
        public Result<string, string> Outcome { get; set; }

        [MemoryPackOrder(2)]
        [MemoryPackAllowSerialize]
        public Maybe<string> Note { get; set; }
    }

    [MemoryPackable(GenerateType.VersionTolerant)]
    public sealed partial class VersionTolerantEnvelopeV2
    {
        [MemoryPackOrder(0)]
        public int Version { get; set; }

        [MemoryPackOrder(1)]
        [MemoryPackAllowSerialize]
        public Result<string, string> Outcome { get; set; }

        [MemoryPackOrder(2)]
        [MemoryPackAllowSerialize]
        public Maybe<string> Note { get; set; }

        [MemoryPackOrder(3)]
        [MemoryPackAllowSerialize]
        public Maybe<SamplePayload> Extra { get; set; }
    }

    /// <summary>Simple netstandard2.1-compatible IBufferWriter&lt;byte&gt; for testing generic TBufferWriter overloads.</summary>
    internal sealed class TestBufferWriter : IBufferWriter<byte>
    {
        private byte[] _buffer = new byte[64];
        private int _written;

        public ReadOnlySpan<byte> WrittenSpan => new ReadOnlySpan<byte>(_buffer, 0, _written);

        public void Advance(int count) => _written += count;

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return new Memory<byte>(_buffer, _written, _buffer.Length - _written);
        }

        public Span<byte> GetSpan(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return new Span<byte>(_buffer, _written, _buffer.Length - _written);
        }

        private void EnsureCapacity(int sizeHint)
        {
            var needed = sizeHint <= 0 ? 16 : sizeHint;
            if (_buffer.Length - _written >= needed)
            {
                return;
            }

            var newSize = _buffer.Length * 2;
            while (newSize - _written < needed)
            {
                newSize *= 2;
            }

            Array.Resize(ref _buffer, newSize);
        }
    }
}
